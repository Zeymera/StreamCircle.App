using System.Security.Cryptography.X509Certificates;
using StreamCircle.App.Gateway;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddFileLogging("gateway");

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();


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

app.MapDefaultEndpoints();
app.UseHttpsRedirection();

app.Use(async (ctx, next) =>
{
    await next();
    // Indexer assignment replaces any value already added by the upstream webapp, preventing duplicates.
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
});

app.UseBotPathFilter();   // drops /wp-admin, /.env, /phpmyadmin, ... before YARP
app.MapReverseProxy();

app.Run();

static string GetBaseDomain(string hostName)
{
    var parts = hostName.Split('.');
    return parts.Length > 2 ? string.Join('.', parts[^2..]) : hostName;
}
