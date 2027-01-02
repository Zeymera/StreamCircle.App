using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using StreamCircle.App.ServiceDefaults;

namespace Microsoft.Extensions.Hosting;

// Adds common .NET Aspire services: service discovery, resilience, health checks, and OpenTelemetry.
// This project should be referenced by each service project in your solution.
// To learn more about using this project, see https://aka.ms/dotnet/aspire/service-defaults
public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";

    // Sources and meters of our own code are named StreamCircle.<something> (for example StreamCircle.App.WebApi).
    private const string OwnTelemetryPrefix = "StreamCircle.*";

    // Named HttpClients that the OTLP exporter requests from IHttpClientFactory (used by the http/protobuf protocol).
    private static readonly string[] OtlpExporterHttpClients = ["OtlpTraceExporter", "OtlpMetricExporter", "OtlpLogExporter"];

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Turn on resilience by default
            http.AddStandardResilienceHandler();

            // Turn on service discovery by default
            http.AddServiceDiscovery();
        });

        // Uncomment the following to restrict the allowed schemes for service discovery.
        // builder.Services.Configure<ServiceDiscoveryOptions>(options =>
        // {
        //     options.AllowedSchemes = ["https"];
        // });

        return builder;
    }

    // Logs, traces and metrics leave the service only as OpenTelemetry (OTLP) to a collector. The collector is deployed
    // by the Infra stack and decides where each signal goes; this project never knows the final receivers.
    // The three signals share one id: the W3C trace id. Logs carry TraceId/SpanId of the current Activity, spans are
    // that trace, and metric points carry it as an exemplar.
    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;

            // Before the exporter: query strings, secrets and e-mail addresses are removed from what leaves the
            // service (the console and file logs stay as they are).
            logging.AddProcessor(new LogPrivacyProcessor());
        });

        var development = builder.Environment.IsDevelopment();

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => TelemetryResource.Configure(resource, builder.Environment))
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    // Npgsql labels its metrics (db.client.connection.pool.name) with the connection string without the password:
                    // host, port, database and user name. A View cannot remove that label without leaving it in the exemplars,
                    // so it stays here and is best deleted by the collector (see Observability.md).
                    .AddNpgsqlInstrumentation()
                    // EF Core's own meter (queries, contexts, migrations); Npgsql pool metrics come from AddNpgsqlInstrumentation.
                    .AddMeter("Microsoft.EntityFrameworkCore")
                    // The meters of the StreamCircle services themselves.
                    .AddMeter(OwnTelemetryPrefix)
                    // A metric point measured inside a sampled trace keeps that trace id (exemplar), so a graph links to a trace.
                    .SetExemplarFilter(ExemplarFilterType.TraceBased);
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(builder.Environment.ApplicationName, OwnTelemetryPrefix)
                    .AddAspNetCoreInstrumentation(options =>
                        // Exclude health check requests from tracing
                        options.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath, StringComparison.InvariantCultureIgnoreCase)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath, StringComparison.InvariantCultureIgnoreCase)
                    )
                    // Uncomment the following line to enable gRPC instrumentation (requires the OpenTelemetry.Instrumentation.GrpcNetClient package)
                    //.AddGrpcClientInstrumentation()
                    .AddHttpClientInstrumentation()
                    // One span per SQL command, tagged with its database.
                    .AddNpgsql()
                    // One span per EF Core command. Statement text is sanitized by the instrumentation and parameter values
                    // are never recorded; the privacy processor drops the text outside Development.
                    .AddEntityFrameworkCoreInstrumentation()
                    .AddProcessor(new TelemetryPrivacyProcessor(development));
            });

        builder.AddOpenTelemetryExporters();

        return builder;
    }

    // Every signal is exported with OTLP when OTEL_EXPORTER_OTLP_ENDPOINT is set (OTEL_EXPORTER_OTLP_PROTOCOL: grpc or
    // http/protobuf). An empty endpoint exports nothing. A value that is not usable must never stop the app from
    // starting: the exporter stays off and a warning is logged at startup. If the collector itself is down the
    // exporters drop what they cannot send (bounded queues), so requests and memory are not affected.
    private static TBuilder AddOpenTelemetryExporters<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var endpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]?.Trim();
        if (string.IsNullOrEmpty(endpoint))
        {
            return builder;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host))
        {
            builder.Services.AddHostedService(sp => new TelemetryNotice(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger("StreamCircle.Telemetry"),
                "OTEL_EXPORTER_OTLP_ENDPOINT is not an absolute http(s) URL such as http://otel-collector:4317; telemetry is not exported."));
            return builder;
        }

        var protocol = builder.Configuration["OTEL_EXPORTER_OTLP_PROTOCOL"]?.Trim();
        if (!string.IsNullOrEmpty(protocol)
            && !string.Equals(protocol, "grpc", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(protocol, "http/protobuf", StringComparison.OrdinalIgnoreCase))
        {
            builder.Services.AddHostedService(sp => new TelemetryNotice(
                sp.GetRequiredService<ILoggerFactory>().CreateLogger("StreamCircle.Telemetry"),
                "OTEL_EXPORTER_OTLP_PROTOCOL must be grpc or http/protobuf; the exporter falls back to its default protocol."));
        }

        builder.Services.AddOpenTelemetry().UseOtlpExporter();

        // The exporter has its own timeouts and retries. With http/protobuf it takes its HttpClient from
        // IHttpClientFactory (these client names), so the standard resilience handler of ConfigureHttpClientDefaults
        // would retry every failed export and log each retry with a stack trace - through the logger that the
        // exporter feeds itself, so a collector outage would flood the console and file logs.
        // RemoveAllResilienceHandlers is still marked experimental; if a package update changes it, this line fails
        // to compile instead of silently bringing the retries back.
#pragma warning disable EXTEXP0001
        foreach (var exporterClient in OtlpExporterHttpClients)
        {
            builder.Services.AddHttpClient(exporterClient).RemoveAllResilienceHandlers();
        }
#pragma warning restore EXTEXP0001

        // Uncomment the following lines to enable the Azure Monitor exporter (requires the Azure.Monitor.OpenTelemetry.AspNetCore package)
        //if (!string.IsNullOrEmpty(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
        //{
        //    builder.Services.AddOpenTelemetry()
        //       .UseAzureMonitor();
        //}

        return builder;
    }

    private sealed class TelemetryNotice(ILogger logger, string message) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken)
        {
            logger.LogWarning("{Message}", message);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // Add a default liveness check to ensure app is responsive
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    /// <summary>
    /// JSON health response: overall status plus one entry per check. Exception details
    /// are deliberately omitted so failures don't leak internals to callers.
    /// </summary>
    public static Task WriteHealthResponse(Microsoft.AspNetCore.Http.HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return System.Text.Json.JsonSerializer.SerializeAsync(context.Response.Body, new
        {
            status = report.Status.ToString(),
            totalMs = (long)report.TotalDuration.TotalMilliseconds,
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                durationMs = (long)e.Value.Duration.TotalMilliseconds,
                data = e.Value.Data
            })
        }, cancellationToken: context.RequestAborted);
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // All health checks must pass for app to be considered ready to accept traffic after starting
        app.MapHealthChecks(HealthEndpointPath, new HealthCheckOptions
        {
            ResponseWriter = WriteHealthResponse
        });

        // Liveness only: no dependency checks run, so "checks" is empty.
        app.MapHealthChecks(HealthEndpointPath + "/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthResponse
        });

        // Only health checks tagged with the "live" tag must pass for app to be considered alive
        app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        });

        return app;
    }
}
