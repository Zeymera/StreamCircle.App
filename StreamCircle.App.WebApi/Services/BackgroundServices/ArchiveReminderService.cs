using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

// Once-per-event "your data will be archived in 14 days" reminder, sent to event
// owners whose event has been in a terminal state (Completed/Cancelled/Archived)
// for at least ReminderAfterTerminalDays and still has files worth saving.
// Runs every 12 hours; idempotent via Event.ArchiveReminderSentAt.
internal sealed class ArchiveReminderService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    TimeProvider time,
    ILogger<ArchiveReminderService> logger) : BackgroundService
{
    private static readonly TimeSpan _pollInterval = TimeSpan.FromHours(12);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SendDueRemindersAsync(stoppingToken);
            try { await Task.Delay(_pollInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task SendDueRemindersAsync(CancellationToken ct)
    {
        // One run = one trace; the e-mails it queues carry this trace to the outbox processor.
        using var activity = AppTelemetry.StartJob("archive reminder");
        try
        {
            // Defaults match the policy described in marketing copy:
            // 3-month full access (90 d) → 14-day warning → archive.
            // So fire the reminder 76 days after the terminal transition.
            var daysAfterTerminal = configuration.GetValue<int?>("ArchiveReminder:DaysAfterTerminal") ?? 76;
            var daysUntilArchive  = configuration.GetValue<int?>("ArchiveReminder:DaysUntilArchive")  ?? 14;
            var minFileCount      = configuration.GetValue<int?>("ArchiveReminder:MinFileCount")      ?? 2; // > 1

            using var scope    = scopeFactory.CreateScope();
            var db             = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var emailService   = scope.ServiceProvider.GetRequiredService<IEmailService>();
            var shortUrlBase   = configuration["AppSettings:ShortUrlBase"]?.TrimEnd('/') ?? "https://streamcircle.app";

            var now    = time.GetUtcNow().UtcDateTime;
            var cutoff = now.AddDays(-daysAfterTerminal);

            // Pull eligible events with the owner's email/firstName/lang in one trip.
            // The file-count subquery filter is applied server-side.
            var dueEvents = await db.EventSet
                .Where(e => (e.Status == EventStatus.Completed
                          || e.Status == EventStatus.Cancelled
                          || e.Status == EventStatus.Archived)
                    && e.ArchiveReminderSentAt == null
                    && e.TerminalStatusAt != null
                    && e.TerminalStatusAt <= cutoff
                    && db.StreamCircleItemSet.Count(s => s.EventId == e.Id) >= minFileCount)
                .Select(e => new
                {
                    EventEntity = e,
                    e.User.EmailAddress,
                    e.User.FirstName,
                    e.User.LangCode,
                    FileCount   = db.StreamCircleItemSet.Count(s => s.EventId == e.Id),
                })
                .Take(100) // bound a single batch in case of a backlog
                .ToListAsync(ct);

            if (dueEvents.Count == 0) return;

            logger.LogInformation("ArchiveReminder: {Count} event(s) due for reminder.", dueEvents.Count);

            foreach (var row in dueEvents)
            {
                var dashboardUrl = $"{shortUrlBase}/dashboard";

                await emailService.SendArchiveReminderAsync(
                    toEmail:          row.EmailAddress,
                    firstName:        row.FirstName,
                    eventName:        row.EventEntity.Name,
                    fileCount:        row.FileCount,
                    daysUntilArchive: daysUntilArchive,
                    dashboardUrl:     dashboardUrl,
                    langCode:         row.LangCode,
                    ct:               ct);

                row.EventEntity.MarkArchiveReminderSent(now);

                logger.LogInformation(
                    "ArchiveReminder: queued for event {EventId} (user lang={Lang}, files={Files}).",
                    row.EventEntity.Id, row.LangCode, row.FileCount);
            }

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(ex, "ArchiveReminderService encountered an error.");
        }
    }
}
