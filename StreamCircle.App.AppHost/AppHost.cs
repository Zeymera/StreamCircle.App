var builder = DistributedApplication.CreateBuilder(args);
// infrastructure
var postgres = builder.AddPostgres("postgres")
    .WithHostPort(5050)
    .AddDatabase("StreamCircle");

var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

var r2AccessKeyId = builder.AddParameter("r2-access-key-id", secret: true);
var r2SecretKey = builder.AddParameter("r2-secret-key", secret: true);
var r2AccountId = builder.AddParameter("r2-account-id", secret: false);
var r2Bucket = builder.AddParameter("r2-bucket", secret: false);

var stripeSecretKey = builder.AddParameter("stripe-secret-key", secret: true);
var stripeWebhookSecret = builder.AddParameter("stripe-webhook-secret", secret: true);
var stripeEventPassPriceIdUsd = builder.AddParameter("stripe-event-pass-price-id-usd", secret: false);
var stripeEventPassPriceIdEur = builder.AddParameter("stripe-event-pass-price-id-eur", secret: false);
var stripeEventPassPriceIdTry = builder.AddParameter("stripe-event-pass-price-id-try", secret: false);

var dpKey = builder.AddParameter("dp-key", secret: true);

// ACS email (see Commands/azure-acs-email-provision.ps1 for provisioning)
var acsConnectionString = builder.AddParameter("acs-connection-string", secret: true);

var emailEncryptionKey = builder.AddParameter("crypto-email-encryption-key", secret: true);
var emailHmacKey = builder.AddParameter("crypto-email-hmac-key", secret: true);

var ollama = builder.AddOllama("ollama")
    .WithVolume("ollama-data", "/root/.ollama");

var ollamaModel = ollama.AddModel("qwen3:1.7b");

// backend
var webapi = builder.AddDotnetProject("webapi", "../StreamCircle.App.WebApi/StreamCircle.App.WebApi.csproj")
    .WithReference(postgres)
    .WithReference(ollamaModel)
    .WaitFor(postgres)
    .WithEnvironment("JwtSetting__SigningKey", jwtSigningKey)
    .WithEnvironment("R2__AccessKeyId", r2AccessKeyId)
    .WithEnvironment("R2__SecretKey", r2SecretKey)
    .WithEnvironment("R2__AccountId", r2AccountId)
    .WithEnvironment("R2__BucketName", r2Bucket)
    .WithEnvironment("Stripe__SecretKey", stripeSecretKey)
    .WithEnvironment("Stripe__WebhookSecret", stripeWebhookSecret)
    .WithEnvironment("Stripe__EventPassPriceIdUsd", stripeEventPassPriceIdUsd)
    .WithEnvironment("Stripe__EventPassPriceIdEur", stripeEventPassPriceIdEur)
    .WithEnvironment("Stripe__EventPassPriceIdTry", stripeEventPassPriceIdTry)
    .WithEnvironment("Acs__ConnectionString", acsConnectionString)
    .WithEnvironment("Crypto__EmailEncryptionKey", emailEncryptionKey)
    .WithEnvironment("Crypto__EmailHmacKey", emailHmacKey)
    .WithHttpHealthCheck("/health");

// There is no gateway in development: open the web app's endpoint (the API has its own endpoint too). In production the
// shared public gateway routes /api/* to the API and everything else to the web app. Browser calls to /api/* that the web
// app does not proxy itself (see FileProxyEndpoints) therefore only work behind a gateway.
//
// Declared before the settings that point at it.
var webapp = builder.AddDotnetProject("webapp", "../StreamCircle.App.Web/StreamCircle.App.Web.csproj")
    .WithHttpHealthCheck("/health");

// Links built by the API (short URLs, Stripe return URLs) point at the web app, which serves /{code} and the pages.
webapi.WithEnvironment("AppSettings__ShortUrlBase", webapp.GetEndpoint("https"));
webapi.WithEnvironment("Stripe__WebBaseUrl", webapp.GetEndpoint("https"));
webapi.WithEnvironment("WebApp__HealthUrl", ReferenceExpression.Create($"{webapp.GetEndpoint("http")}/health/live"));

webapp
    .WithReference(webapi)
    .WaitFor(webapi)
    .WithEnvironment("DataProtection__Key", dpKey)
    // Use the webapi's plain HTTP endpoint for server-to-server calls in dev.
    // https+http:// triggers SSL (CRL checks on Windows hang ~10s) → use http:// directly.
    // In production, docker-compose sets ApiGateway__BaseUrl to the API's container name.
    .WithEnvironment("ApiGateway__BaseUrl", webapi.GetEndpoint("http"))
    .WithExternalHttpEndpoints();



builder.Build().Run();
