using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;

namespace StreamCircle.App.WebApi.Services;

internal sealed class EventActivationService(
    IServiceScopeFactory scopeFactory,
    ILogger<EventActivationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ActivatePendingEventsAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
        }
    }

    private async Task ActivatePendingEventsAsync(CancellationToken ct)
    {
        // One run = one trace, so the log lines and database spans of the run share a trace id.
        using var activity = AppTelemetry.StartJob("event activation");
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var threshold = DateTime.UtcNow.AddDays(1);
            var events = await db.EventSet
                .Where(e => e.Status == EventStatus.Waiting && e.DateTime <= threshold)
                .ToListAsync(ct);

            if (events.Count == 0) return;

            foreach (var ev in events)
                ev.Activate();

            await db.SaveChangesAsync(ct);
            logger.LogInformation("Auto-activated {Count} event(s) due within 24 h.", events.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error);
            logger.LogError(ex, "EventActivationService encountered an error.");
        }
    }
}
