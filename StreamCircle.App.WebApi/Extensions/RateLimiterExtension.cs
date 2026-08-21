using System.Threading.RateLimiting;

namespace StreamCircle.App.WebApi.Extensions;

internal static class RateLimiterExtension
{
    public static IServiceCollection InstallRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Per-IP sliding window: max 10 login attempts per minute.
            options.AddPolicy("login", ctx =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        Window            = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 2,
                        PermitLimit       = 10,
                        QueueLimit        = 0,
                    }));

            // Per-IP sliding window: max 5 forgot-password requests per 15 minutes.
            options.AddPolicy("forgot-password", ctx =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        Window            = TimeSpan.FromMinutes(15),
                        SegmentsPerWindow = 3,
                        PermitLimit       = 5,
                        QueueLimit        = 0,
                    }));

            // Per-IP sliding window: max 5 verification-email resends per 15 minutes.
            options.AddPolicy("resend-verification", ctx =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        Window            = TimeSpan.FromMinutes(15),
                        SegmentsPerWindow = 3,
                        PermitLimit       = 5,
                        QueueLimit        = 0,
                    }));

            // Per-IP sliding window: max 10 code-verification attempts per 10 minutes,
            // to slow down brute-forcing the 6-digit code (each code is also capped at
            // 5 attempts server-side — see EmailVerificationCode.IsUsable).
            options.AddPolicy("verify-email-code", ctx =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        Window            = TimeSpan.FromMinutes(10),
                        SegmentsPerWindow = 2,
                        PermitLimit       = 10,
                        QueueLimit        = 0,
                    }));
        });
        return services;
    }
}
