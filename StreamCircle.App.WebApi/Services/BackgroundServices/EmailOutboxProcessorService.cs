using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Emails;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class EmailOutboxProcessorService(
    IServiceScopeFactory scopeFactory,
    ILogger<EmailOutboxProcessorService> logger) : BackgroundService
{
    private const int BatchSize = 10;
    private static readonly TimeSpan _interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run immediately on startup — don't make the first email wait 30 s.
        await SafeProcessAsync(stoppingToken);

        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await SafeProcessAsync(stoppingToken);
    }

    private async Task SafeProcessAsync(CancellationToken ct)
    {
        // One batch run = one trace (claiming the rows, saving the result). Each e-mail is sent in the trace of the
        // request that queued it, linked back to this run.
        using var activity = AppTelemetry.StartJob("email outbox batch");
        try
        {
            await ProcessBatchAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(ex, "Unexpected error in email outbox processor.");
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        logger.LogDebug("Email outbox processor tick started.");

        using var scope  = scopeFactory.CreateScope();
        var dbContext    = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var emailSender  = scope.ServiceProvider.GetRequiredService<IOutboundEmailSender>();
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var executionStrategy = dbContext.Database.CreateExecutionStrategy();
        var emails = new List<OutboxEmail>();

        try
        {
            await executionStrategy.ExecuteAsync(async () =>
            {
                var batch = await dbContext.OutboxEmailSet
                    .FromSqlRaw(
                        @"SELECT * FROM ""OutboxEmails"" WHERE ""Status"" = 'Pending' ORDER BY ""CreatedAt"" LIMIT {0} FOR UPDATE SKIP LOCKED",
                        BatchSize)
                    .ToListAsync(ct);

                logger.LogDebug("Email outbox: found {Count} pending emails.", batch.Count);

                if (batch.Count == 0)
                    return;

                var lockTime = timeProvider.GetUtcNow().UtcDateTime;
                foreach (var e in batch)
                    e.MarkProcessing(lockTime);

                await dbContext.SaveChangesAsync(ct);

                emails = batch;
                logger.LogInformation("Email outbox: claimed {Count} emails for processing.", emails.Count);
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email outbox: failed to claim emails.");
            return;
        }

        var sent   = 0;
        var failed = 0;

        foreach (var email in emails)
        {
            if (await SendEmailAsync(email, emailSender, timeProvider, ct))
                sent++;
            else
                failed++;
        }

        await dbContext.SaveChangesAsync(ct);

        // The processor ticks every 30 s; an empty batch is noise at Information level.
        var level = sent + failed > 0 ? LogLevel.Information : LogLevel.Debug;
        logger.Log(level,
            "Email outbox: batch complete — {Sent} sent, {Failed} failed.",
            sent, failed);
    }

    // A method of its own, so the trace context of one send ends with it: the next e-mail and the batch summary
    // above run in the batch's trace again.
    private async Task<bool> SendEmailAsync(
        OutboxEmail email, IOutboundEmailSender emailSender, TimeProvider timeProvider, CancellationToken ct)
    {
        // Continues the trace of the request (or job run) that queued the e-mail; linked to the batch that picked it up.
        using var activity = AppTelemetry.StartConsumer(
            "email outbox send", email.TraceParent, Activity.Current?.Context ?? default);
        activity?.SetTag("outbox.email.id", email.Id);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        // The subject is not logged: it carries text typed by users (event names, the contact topic).
        logger.LogInformation(
            "Email outbox: sending email {Id} | To={To}.",
            email.Id, email.To.MaskEmail());
        try
        {
            var result = await emailSender.SendAsync(email.From, email.To, email.Subject, email.HtmlBody, ct);
            if (result.Success)
            {
                email.MarkSent(now);
                logger.LogInformation(
                    "Email outbox: email {Id} delivered successfully to {To}.",
                    email.Id, email.To.MaskEmail());
                return true;
            }

            email.MarkFailed(result.Error ?? "Unknown error", now);
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(
                "Email outbox: failed to deliver email {Id} to {To}. Error={Error}",
                email.Id, email.To.MaskEmail(), result.Error);
            return false;
        }
        catch (Exception ex)
        {
            email.MarkFailed(ex.Message, now);
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(ex,
                "Email outbox: failed to deliver email {Id} to {To}. Error={Error}",
                email.Id, email.To.MaskEmail(), ex.Message);
            return false;
        }
    }
}
