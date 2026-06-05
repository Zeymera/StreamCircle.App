using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Dashboard;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.Dashboard;

internal static class DashboardEndpointBuilder
{
    public static IEndpointRouteBuilder MapDashboardEndPoints(this IEndpointRouteBuilder app)
    {
        var dashboard = app.MapGroup("/api/dashboard").RequireAuthorization();

        dashboard.MapGet("/stats", GetStats)
            .WithName("GetDashboardStats")
            .Produces<DashboardStatsResponse>()
            .ProducesProblem(401);

        dashboard.MapGet("/events", GetRecentEvents)
            .WithName("GetDashboardRecentEvents")
            .Produces<IReadOnlyList<DashboardEventItem>>()
            .ProducesProblem(401);

        return app;
    }

    private static async Task<IResult> GetStats(
        AppDbContext db,
        ICurrentUserService currentUser,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Dashboard");
        var ctx    = await currentUser.ResolveAsync(ct);        
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("GetStats: anonymous user cannot view stats.");
            return TypedResults.NotFound();
        }
        var userId = ctx.Id.Value;

        var stats = await db.UserStatsSet
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        // Fallback: count from source tables if stats record not yet initialised
        int totalEvents, totalFiles;
        long totalUploads, totalDownloads;

        if (stats is not null)
        {
            totalEvents    = stats.TotalEvents;
            totalFiles     = stats.TotalFiles;
            totalUploads   = stats.TotalUploadCount;
            totalDownloads = stats.TotalDownloadCount;
        }
        else
        {
            totalEvents = await db.EventSet.CountAsync(e => e.UserId == userId, ct);
            var fileAgg = await db.StreamCircleItemSet
                .Where(s => s.Event.UserId == userId)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Files     = g.Count(),
                    Uploads   = g.Sum(s => (long)s.UploadCount),
                    Downloads = g.Sum(s => (long)s.DownloadCount),
                })
                .FirstOrDefaultAsync(ct);
            totalFiles     = fileAgg?.Files     ?? 0;
            totalUploads   = fileAgg?.Uploads   ?? 0;
            totalDownloads = fileAgg?.Downloads ?? 0;
        }

        var today        = time.GetUtcNow().UtcDateTime.Date;
        var activeEvents = await db.EventSet.CountAsync(
            e => e.UserId == userId
              && e.DateTime.Date >= today
              && e.Status != EventStatus.Cancelled, ct);

        logger.LogDebug("GetStats: user {UserId} — events={Events} active={Active} files={Files}.",
            userId, totalEvents, activeEvents, totalFiles);

        return TypedResults.Ok(new DashboardStatsResponse(
            TotalEvents:    totalEvents,
            ActiveEvents:   activeEvents,
            TotalFiles:     totalFiles,
            TotalUploads:   (int)totalUploads,
            TotalDownloads: (int)totalDownloads));
    }

    private static async Task<IResult> GetRecentEvents(
        AppDbContext db,
        ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Dashboard");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (ctx.Id.IsEmpty)
        {
            logger.LogWarning("GetRecentEvents: anonymous user cannot view recent events.");
            return TypedResults.NotFound();
        }

        var userId = ctx.Id.Value;

        var events = await db.EventSet
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.DateTime)
            .Take(6)
            .Select(e => new DashboardEventItem(
                e.Id,
                e.Name,
                e.DateTime,
                e.Streams.Count,
                e.Status.ToString(),
                db.ShortUrlSet
                    .Where(s => s.EventId == e.Id)
                    .Select(s => s.GeneratedUrl)
                    .FirstOrDefault()))
            .ToListAsync(ct);

        return TypedResults.Ok<IReadOnlyList<DashboardEventItem>>(events);
    }
}
