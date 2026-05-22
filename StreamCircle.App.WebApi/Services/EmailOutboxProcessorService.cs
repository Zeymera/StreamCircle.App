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
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Unexpected error in email outbox processor.");
            }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope    = scopeFactory.CreateScope();
        var dbContext      = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var resend         = scope.ServiceProvider.GetRequiredService<IResend>();
        var timeProvider   = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        // Atomically claim pending rows so parallel instances never double-process the same row.
        // FOR UPDATE SKIP LOCKED skips any row another transaction already locked.
        await using var tx = await dbContext.Database.BeginTransactionAsync(ct);

        List<OutboxEmail> emails;
        try
        {
            emails = await dbContext.OutboxEmailSet
                .FromSqlRaw(
                    @"SELECT * FROM ""OutboxEmails"" WHERE ""Status"" = 'Pending' ORDER BY ""CreatedAt"" LIMIT {0} FOR UPDATE SKIP LOCKED",
                    BatchSize)
                .ToListAsync(ct);

            if (emails.Count == 0)
            {
                await tx.RollbackAsync(ct);
                return;
            }

            var lockTime = timeProvider.GetUtcNow().UtcDateTime;
            foreach (var e in emails)
                e.MarkProcessing(lockTime);

            await dbContext.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to claim outbox emails — rolling back.");
            await tx.RollbackAsync(ct);
            return;
        }

        // Send each email outside the transaction; status is already 'Processing' so
        // no other instance will pick these rows up even if we take a while.
        foreach (var email in emails)
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            try
            {
                var message = new EmailMessage
                {
                    From    = email.From,
                    Subject = email.Subject,
                    HtmlBody = email.HtmlBody,
                };
                message.To.Add(email.To);

                await resend.EmailSendAsync(message, ct);
                email.MarkSent(now);
                logger.LogInformation("Outbox email {Id} sent to {To}.", email.Id, MaskEmail(email.To));
            }
            catch (Exception ex)
            {
                email.MarkFailed(ex.Message, now);
                logger.LogError(ex, "Failed to send outbox email {Id} to {To}.", email.Id, MaskEmail(email.To));
            }
        }

        await dbContext.SaveChangesAsync(ct);
    }

    private static string MaskEmail(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
