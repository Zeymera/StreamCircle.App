using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace StreamCircle.App.ServiceDefaults;

// The services accept calls only from the public gateway. The gateway adds a shared secret in a header to every request it
// forwards (and removes any value a client sent). A service with the switch on answers 403 with an empty body to any request
// without the right value, except /health and /alive (container health checks run inside the container network).
// Configuration (section "Gateway"):
//   Gateway:RequireHeader  true or false. Default: true, except in the Development environment (false).
//   Gateway:SharedSecret   the secret. Environment variable Gateway__SharedSecret. Never put it in a file in the repository.
// A service with RequireHeader on and no secret refuses to start.
// Calls between our own services (web app to API, our gateway to both) send the same header with the same secret.
public sealed class GatewayTrustSettings
{
    public const string HeaderName = "X-StreamCircle-Gateway";

    public bool RequireHeader { get; init; }

    public string? SharedSecret { get; init; }

    public static GatewayTrustSettings From(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var section = configuration.GetSection("Gateway");
        var require = section.GetValue<bool?>("RequireHeader") ?? !environment.IsDevelopment();
        // Trimmed: HTTP drops the blanks around a header value, so a secret with a stray blank or line break (pasted into a
        // variable) could otherwise never match what arrives.
        var secret = section["SharedSecret"]?.Trim();
        if (require && string.IsNullOrEmpty(secret))
            throw new InvalidOperationException(
                "Gateway:RequireHeader is on but Gateway:SharedSecret is not set. Set the Gateway__SharedSecret environment variable, " +
                "or set Gateway:RequireHeader to false (development only).");

        return new GatewayTrustSettings { RequireHeader = require, SharedSecret = string.IsNullOrEmpty(secret) ? null : secret };
    }
}

public static class GatewayTrust
{
    // Used by container health checks inside the container network, so they need no header.
    private static readonly string[] OpenPaths = ["/health", "/alive"];

    /// <summary>Reads and validates the settings (throws at start-up when the switch is on and the secret is missing).</summary>
    public static TBuilder AddGatewayTrust<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton(GatewayTrustSettings.From(builder.Configuration, builder.Environment));
        return builder;
    }

    /// <summary>
    /// Rejects with 403 (empty body) every request that lacks the gateway header, except /health and /alive.
    /// Call it first in the pipeline, so nothing else runs for a caller that did not come through the gateway.
    /// </summary>
    public static IApplicationBuilder UseGatewayTrust(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var settings = app.ApplicationServices.GetRequiredService<GatewayTrustSettings>();
        if (!settings.RequireHeader)
            return app;

        var logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("StreamCircle.GatewayTrust");
        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(settings.SharedSecret!));
        var limiter = new WarningLimiter(TimeSpan.FromSeconds(30));

        return app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (IsOpen(path) || HasValidHeader(context.Request, expected))
            {
                await next(context);
                return;
            }

            if (limiter.TryAcquire(out var suppressed))
                logger.LogWarning(
                    "Rejected {Method} {Path}: the {Header} header is missing or wrong (calls must come through the gateway). {Suppressed} similar rejections were not logged.",
                    context.Request.Method, path.ToString(), GatewayTrustSettings.HeaderName, suppressed);

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        });
    }

    /// <summary>
    /// For an HttpClient that calls one of our own services (the web app's API clients): sends the gateway header on every request.
    /// The client does not follow redirects, because the header would go along to the redirect target (for example R2).
    /// </summary>
    public static IHttpClientBuilder AddGatewayTrustHeader(this IHttpClientBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder
            .AddHttpMessageHandler(services => new GatewayTrustHandler(services.GetRequiredService<GatewayTrustSettings>()))
            .UseSocketsHttpHandler((handler, _) => handler.AllowAutoRedirect = false);
    }

    internal static bool HasValidHeader(HttpRequest request, byte[] expectedHash)
    {
        var values = request.Headers[GatewayTrustSettings.HeaderName];
        if (values.Count != 1 || values[0] is not { Length: > 0 } value)
            return false;

        // Both sides are hashed first, so the comparison has the same length for every input.
        return CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(value)), expectedHash);
    }

    private static bool IsOpen(PathString path)
    {
        foreach (var open in OpenPaths)
            if (path.StartsWithSegments(open, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    // Puts the secret on a call to one of our own services. A value the caller set is replaced. Without a secret (development)
    // the request is left alone.
    private sealed class GatewayTrustHandler(GatewayTrustSettings settings) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrEmpty(settings.SharedSecret))
            {
                request.Headers.Remove(GatewayTrustSettings.HeaderName);
                request.Headers.TryAddWithoutValidation(GatewayTrustSettings.HeaderName, settings.SharedSecret);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class WarningLimiter(TimeSpan interval)
    {
        private readonly Lock _gate = new();
        private long _lastTicks = long.MinValue;
        private int _suppressed;

        public bool TryAcquire(out int suppressed)
        {
            lock (_gate)
            {
                var now = Environment.TickCount64;
                if (_lastTicks != long.MinValue && now - _lastTicks < interval.TotalMilliseconds)
                {
                    _suppressed++;
                    suppressed = 0;
                    return false;
                }

                _lastTicks = now;
                suppressed = _suppressed;
                _suppressed = 0;
                return true;
            }
        }
    }
}
