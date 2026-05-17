using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Infrastructure;

namespace StreamCircle.App.WebApi.EndPoints.ShortUrls;

internal static class ShortUrlEndpointBuilder
{
    public static IEndpointRouteBuilder MapShortUrlEndPoints(this IEndpointRouteBuilder app)
    {
        // Anonymous — guests access this when scanning QR codes
        app.MapGet("/api/short/{code}", Resolve)
            .WithName("ResolveShortUrl")
            .Produces<Guid>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AllowAnonymous();

        return app;
    }

    private static async Task<IResult> Resolve(
        string code,
        AppDbContext db,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("ShortUrl");

        var shortUrl = await db.ShortUrlSet
            .FirstOrDefaultAsync(s => s.Code == code, ct);

        if (shortUrl is null)
        {
            logger.LogWarning("ShortUrl not found for code {Code}.", code);
            return TypedResults.NotFound();
        }

        shortUrl.IncrementVisitedCount();
        await db.SaveChangesAsync(ct);

        logger.LogInformation("ShortUrl resolved: code={Code} eventId={EventId} visits={Count}.",
            code, shortUrl.EventId, shortUrl.VisitedCount);

        return TypedResults.Ok(shortUrl.EventId);
    }
}
