using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Dashboard;
using StreamCircle.App.Domain.Enums;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Dashboard;

internal static class DashboardEndpointBuilder
{
    public static IEndpointRouteBuilder MapDashboardEndPoints(this IEndpointRouteBuilder app)
    {
        var dashboard = app.MapGroup("/api/dashboard").RequireAuthorization().AddEndpointFilter<ResolvedUserFilter>();

        dashboard.MapGet("/stats", GetStats)
            .WithName("GetDashboardStats")
            .Produces<ApiResponse<DashboardStatsResponse>>()
            .ProducesProblem(401);

        dashboard.MapGet("/events", GetRecentEvents)
            .WithName("GetDashboardRecentEvents")
            .Produces<ApiResponse<IReadOnlyList<DashboardEventItem>>>()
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
        var userId = (await currentUser.ResolveAsync(ct)).Id.Value;

        var stats = await db.UserStatsSet
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);

        // Fallback: count from source tables if stats record not yet initialised
        int totalEvents, totalFiles;
        long totalUploads, totalDownloads;
        int deletedFiles, deletedImages, deletedVideos;

        if (stats is not null)
        {
            totalEvents    = stats.TotalEvents;
            totalFiles     = stats.TotalFiles;
            totalUploads   = stats.TotalUploadCount;
            totalDownloads = stats.TotalDownloadCount;
            deletedFiles   = stats.TotalDeletedFiles;
            deletedImages  = stats.TotalDeletedImages;
            deletedVideos  = stats.TotalDeletedVideos;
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
                }).FirstOrDefaultAsync(ct);

            totalFiles     = fileAgg?.Files     ?? 0;
            totalUploads   = fileAgg?.Uploads   ?? 0;
            totalDownloads = fileAgg?.Downloads ?? 0;
            // Deleted counts are not recoverable from live data; start at 0 until UserStats is initialised
            deletedFiles   = 0;
            deletedImages  = 0;
            deletedVideos  = 0;
        }

        var today        = time.GetUtcNow().UtcDateTime.Date;
        var activeEvents = await db.EventSet.CountAsync(
            e => e.UserId == userId
              && e.DateTime.Date >= today
              && e.Status != EventStatus.Cancelled, ct);

        logger.LogDebug("GetStats: user {UserId} — events={Events} active={Active} files={Files} deleted={Deleted}.",
            userId, totalEvents, activeEvents, totalFiles, deletedFiles);

        return ApiOk(new DashboardStatsResponse(
            TotalEvents:    totalEvents,
            ActiveEvents:   activeEvents,
            TotalFiles:     totalFiles,
            TotalUploads:   (int)totalUploads,
            TotalDownloads: (int)totalDownloads,
            DeletedFiles:   deletedFiles,
            DeletedImages:  deletedImages,
            DeletedVideos:  deletedVideos));
    }

    private static async Task<IResult> GetRecentEvents(
        AppDbContext db,
        ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Dashboard");
        var userId = (await currentUser.ResolveAsync(ct)).Id.Value;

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

        return ApiOk<IReadOnlyList<DashboardEventItem>>(events);
    }
}
