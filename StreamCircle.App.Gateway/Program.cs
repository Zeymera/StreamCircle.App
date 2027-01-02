using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Rewrite;
using StreamCircle.App.Gateway;
using StreamCircle.App.ServiceDefaults;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddFileLogging("gateway");
builder.AddGatewayTrust();   // the secret is added to requests for the API and the web app; with the check on it must be set (see README, "Gateway trust header")

// A public gateway in front of this one ends TLS and sends X-Forwarded-For/-Proto/-Host. Without this, Request.Scheme stays
// "http" (HTTP->HTTPS redirect loop, redirects to http://), the Grafana host route never matches, and the web app is told the
// wrong public URL. Clearing the known networks trusts any sender; that is safe because UseGatewayTrust runs first below, so only
// a caller with the gateway secret gets this far (and the headers are not read at all while that check is off).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto |
        ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Aggregate downstream health so https://<domain>/health shows the whole stack.
// "postgres" is the API's DB check, relayed via the API's /health/pg-health.
builder.Services.AddHealthChecks()
    .AddDownstreamHealthCheck("webapi", builder.Configuration["Health:WebApiUrl"], "/health/live")
    .AddDownstreamHealthCheck("postgres", builder.Configuration["Health:WebApiUrl"], "/health/pg-health")
    .AddDownstreamHealthCheck("webapp", builder.Configuration["Health:WebAppUrl"], "/health/live");

var proxy = builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver()
    .AddGatewaySecretHeader();   // the API and the web app get the gateway header; other routes (Grafana) never see it

// Optional Grafana route: only registered when Gateway:GrafanaAppUrl (GRAFANA_APP_URL) is set.
// Matches that host only (Order 0, ahead of /api and the catch-all) and forwards the original Host
// header so Grafana's root_url redirects work. YARP proxies WebSockets (Grafana Live) by default.
// The gateway is the only way into the site, so a bad value must not stop it: the route is skipped
// and a warning is logged once the host is built.
string? grafanaHost = null;
string? grafanaWarning = null;
var grafanaAppUrl = builder.Configuration["Gateway:GrafanaAppUrl"]?.Trim();
var grafanaUrl = builder.Configuration["Gateway:GrafanaUrl"]?.Trim();
if (string.IsNullOrEmpty(grafanaUrl)) grafanaUrl = "http://infra-grafana:3000";

if (!string.IsNullOrEmpty(grafanaAppUrl))
{
    var grafanaAppUri = AsHttpUri(grafanaAppUrl);
    if (grafanaAppUri is null)
        grafanaWarning = $"Gateway:GrafanaAppUrl (GRAFANA_APP_URL) '{grafanaAppUrl}' is not an absolute http(s) URL such as https://monitor.example.com; the Grafana route is disabled.";
    else if (AsHttpUri(grafanaUrl) is null)
        grafanaWarning = $"Gateway:GrafanaUrl (GRAFANA_URL) '{grafanaUrl}' is not an absolute http(s) URL such as http://infra-grafana:3000; the Grafana route is disabled.";
    else
        grafanaHost = grafanaAppUri.Host;
}

if (grafanaHost is not null)
{
    proxy.LoadFromMemory(
        [
            new RouteConfig
            {
                RouteId = "grafana-route",
                ClusterId = "grafana",
                Order = 0,
                Match = new RouteMatch { Hosts = [grafanaHost], Path = "{**catch-all}" },
                Transforms = [new Dictionary<string, string> { ["RequestHeaderOriginalHost"] = "true" }]
            }
        ],
        [
            new ClusterConfig
            {
                ClusterId = "grafana",
                Destinations = new Dictionary<string, DestinationConfig>
                {
                    ["destination1"] = new() { Address = grafanaUrl }
                }
            }
        ]);
}


if (builder.Environment.IsProduction())
{
    var certDir = builder.Configuration["Gateway:CertificateDirectory"] ?? "/etc/ssl/cloudflare";
    var domains = new[] { "streamcircle.app", "anindapaylas.tr", "streamcircle.nl" };

    var certs = new Dictionary<string, X509Certificate2>();
    foreach (var domain in domains)
    {
        var certFile = Path.Combine(certDir, $"{domain}.pem");
        var keyFile  = Path.Combine(certDir, $"{domain}.key");
        if (File.Exists(certFile) && File.Exists(keyFile))
        {
#pragma warning disable CA2000  // certs are owned by the dictionary for server lifetime
            certs[domain] = X509Certificate2.CreateFromPemFile(certFile, keyFile);
#pragma warning restore CA2000
        }
    }

    if (!certs.TryGetValue("streamcircle.app", out var primaryCert))
        throw new InvalidOperationException(
            $"Primary certificate not found at {Path.Combine(certDir, "streamcircle.app.pem")}");


    builder.WebHost.UseKestrel(options =>
    {
        options.ListenAnyIP(8080);   // HTTP — redirected to HTTPS
        options.ListenAnyIP(8443, listenOptions =>
        {
            listenOptions.UseHttps(httpsOptions =>
            {
                httpsOptions.ServerCertificateSelector = (_, hostName) =>
                {
                    var baseDomain = GetBaseDomain(hostName ?? "streamcircle.app");
                    return certs.TryGetValue(baseDomain, out var cert) ? cert : primaryCert;
                };
            });
        });
    });

    // Redirect URL uses the external port (443), not the internal Kestrel port (8443)
    builder.Services.AddHttpsRedirection(options =>
    {
        options.HttpsPort = 443;
        options.RedirectStatusCode = StatusCodes.Status301MovedPermanently;
    });
}

var app = builder.Build();

// With the check on (this gateway behind the shared public gateway): first in the pipeline, so only a caller that sends the secret
// gets past this point. Then the forwarded headers, which are believed only while that check is on; with it off (this gateway is
// the public entry, or Development) a client could otherwise choose its own scheme, host and address.
app.UseGatewayTrust();
if (app.Services.GetRequiredService<GatewayTrustSettings>().RequireHeader)
    app.UseForwardedHeaders();

if (grafanaWarning is not null)
    app.Logger.LogWarning("{Message}", grafanaWarning);

app.MapDefaultEndpoints();
app.MapHealthChecks("/health/pg-health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = r => r.Name == "postgres",
    ResponseWriter = Microsoft.Extensions.Hosting.Extensions.WriteHealthResponse
});
app.UseHttpsRedirection();

app.Use(async (ctx, next) =>
{
    // OnStarting runs after YARP copies upstream response headers but before they are flushed
    // to the downstream client. Using the indexer replaces any duplicate from the webapp.
    // Setting headers after await next() is wrong for streamed responses — by then the full
    // response (headers + body) has already been sent, causing ERR_QUIC_PROTOCOL_ERROR on HTTP/3.
    ctx.Response.OnStarting(() =>
    {
        ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
        ctx.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        return Task.CompletedTask;
    });
    await next();
});

app.UseBotPathFilter(grafanaHost);   // drops /wp-admin, /.env, /phpmyadmin, ... before YARP (not for the Grafana host)

// www -> non-www within the same domain only (never across domains).
// HTTP -> HTTPS is already handled by UseHttpsRedirection above.
app.UseRewriter(new RewriteOptions().AddRedirectToNonWwwPermanent());

app.MapReverseProxy();

app.Run();

static string GetBaseDomain(string hostName)
{
    var parts = hostName.Split('.');
    return parts.Length > 2 ? string.Join('.', parts[^2..]) : hostName;
}

// "monitor.example.com" has no scheme and "host:8080" parses as an absolute URI whose scheme is "host",
// so only an http(s) URL with a host counts.
static Uri? AsHttpUri(string value) =>
    Uri.TryCreate(value, UriKind.Absolute, out var uri)
    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
    && !string.IsNullOrEmpty(uri.Host)
        ? uri
        : null;
