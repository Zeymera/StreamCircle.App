using Microsoft.EntityFrameworkCore;
using Resend;
using StreamCircle.App.Domain.Emails;
using StreamCircle.App.Infrastructure;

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
        try
        {
            await ProcessBatchAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Unexpected error in email outbox processor.");
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        logger.LogDebug("Email outbox processor tick started.");

        using var scope  = scopeFactory.CreateScope();
        var dbContext    = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var resend       = scope.ServiceProvider.GetRequiredService<IResend>();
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
            var now = timeProvider.GetUtcNow().UtcDateTime;
            logger.LogInformation(
                "Email outbox: sending email {Id} | Subject={Subject} | To={To}.",
                email.Id, email.Subject, MaskEmail(email.To));
            try
            {
                var message = new EmailMessage
                {
                    From     = email.From,
                    Subject  = email.Subject,
                    HtmlBody = email.HtmlBody,
                };
                message.To.Add(email.To);

                await resend.EmailSendAsync(message, ct);
                email.MarkSent(now);
                sent++;
                logger.LogInformation(
                    "Email outbox: email {Id} delivered successfully to {To}.",
                    email.Id, MaskEmail(email.To));
            }
            catch (Exception ex)
            {
                email.MarkFailed(ex.Message, now);
                failed++;
                logger.LogError(ex,
                    "Email outbox: failed to deliver email {Id} to {To}. Error={Error}",
                    email.Id, MaskEmail(email.To), ex.Message);
            }
        }

        await dbContext.SaveChangesAsync(ct);
        logger.LogInformation(
            "Email outbox: batch complete — {Sent} sent, {Failed} failed.",
            sent, failed);
    }

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
