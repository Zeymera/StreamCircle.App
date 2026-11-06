using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using static System.Net.WebRequestMethods;

var builder = DistributedApplication.CreateBuilder(args);
// infrastructure
var postgres = builder.AddPostgres("postgres")
    .WithHostPort(5050)
    .AddDatabase("StreamCircle");

var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

var r2AccessKeyId = builder.AddParameter("r2-access-key-id", secret: true);
var r2SecretKey   = builder.AddParameter("r2-secret-key",    secret: true);
var r2AccountId   = builder.AddParameter("r2-account-id",    secret: false);
var r2Bucket      = builder.AddParameter("r2-bucket",        secret: false);

var stripeSecretKey       = builder.AddParameter("stripe-secret-key",         secret: true);
var stripeWebhookSecret   = builder.AddParameter("stripe-webhook-secret",     secret: true);
var stripeEventPassPriceIdUsd = builder.AddParameter("stripe-event-pass-price-id-usd", secret: false);
var stripeEventPassPriceIdEur = builder.AddParameter("stripe-event-pass-price-id-eur", secret: false);
var stripeEventPassPriceIdTry = builder.AddParameter("stripe-event-pass-price-id-try", secret: false);

var dpKey       = builder.AddParameter("dp-key",        secret: true);
var resendApiKey = builder.AddParameter("resend-apikey", secret: true);

// ACS email — added alongside Resend during the migration; not yet the
// default. Set Parameters:email-provider = "Acs" via user-secrets locally
// to test it (see Commands/azure-acs-email-provision.ps1 for provisioning).
var acsConnectionString = builder.AddParameter("acs-connection-string", secret: true);
var emailProvider       = builder.AddParameter("email-provider", value: "Resend");

var emailEncryptionKey = builder.AddParameter("crypto-email-encryption-key", secret: true);
var emailHmacKey = builder.AddParameter("crypto-email-hmac-key", secret: true);

var ollama = builder.AddOllama("ollama")
    .WithVolume("ollama-data", "/root/.ollama");    

var ollamaModel = ollama.AddModel("qwen3:1.7b");

// backend
var webapi = builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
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
    .WithEnvironment("Resend__ApiKey", resendApiKey)
    .WithEnvironment("Acs__ConnectionString", acsConnectionString)
    .WithEnvironment("Email__Provider", emailProvider)
    .WithEnvironment("Crypto__EmailEncryptionKey", emailEncryptionKey)
    .WithEnvironment("Crypto__EmailHmacKey", emailHmacKey)
    .WithHttpHealthCheck("/health");

// Declare webapp early so the gateway can reference it for service discovery.
// Without this, Aspire never injects services__webapp__* env vars into the gateway,
// so YARP's https+http://webapp destination can't resolve and falls back to
// DNS lookup of "webapp:443" — which fails in dev.
var webapp = builder.AddProject<Projects.StreamCircle_App_Web>("webapp")
    .WithHttpHealthCheck("/health");

// Gateway must be declared before setting gateway-relative env vars on webapi.
// References both webapi and webapp so YARP's service-discovery destination
// resolver can resolve https+http://webapi and https+http://webapp in dev.
// Does NOT WaitFor(webapp) — that would create a circular wait (webapp waits
// for webapi; gateway waits for webapi too, and webapp doesn't need the
// gateway to be up before it can start serving requests).
var apiGateway = builder.AddProject<Projects.StreamCircle_App_Gateway>("api-gateway")
    .WithReference(webapi)
    .WithReference(webapp)
    .WithEnvironment("Health__WebApiUrl", webapi.GetEndpoint("http"))
    .WithEnvironment("Health__WebAppUrl", webapp.GetEndpoint("http"))
    .WaitFor(webapi);

webapi.WithEnvironment("AppSettings__ShortUrlBase", apiGateway.GetEndpoint("https"));
webapi.WithEnvironment("Stripe__WebBaseUrl", webapp.GetEndpoint("https"));
webapi.WithEnvironment("WebApp__HealthUrl", ReferenceExpression.Create($"{webapp.GetEndpoint("http")}/health/live"));

webapp
    .WithReference(webapi)
    .WithReference(apiGateway)
    .WaitFor(webapi)
    .WithEnvironment("DataProtection__Key", dpKey)
    // Use the webapi's plain HTTP endpoint for server-to-server calls in dev.
    // https+http:// triggers SSL (CRL checks on Windows hang ~10s) → use http:// directly.
    // In production, ApiGateway__BaseUrl is set to http://webapi:8080 via docker-compose.
    .WithEnvironment("ApiGateway__BaseUrl", webapi.GetEndpoint("http"))
    .WithExternalHttpEndpoints();



builder.Build().Run();
