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
var stripeStarterPriceId  = builder.AddParameter("stripe-starter-price-id",   secret: false);
var stripeProPriceId      = builder.AddParameter("stripe-pro-price-id",       secret: false);
var stripeUnlimitedPriceId = builder.AddParameter("stripe-unlimited-price-id", secret: false);

var dpKey       = builder.AddParameter("dp-key",        secret: true);
var resendApiKey = builder.AddParameter("resend-apikey", secret: true);

var ollama = builder.AddOllama("ollama")
    .WithBindMount("./ollama-data", "/root/.ollama");

var ollamaModel = ollama.AddModel("qwen2.5:3b");

// backend
var webapi = builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(postgres)
    .WithReference(ollama)
    .WithReference(ollamaModel)
    .WaitFor(postgres)
    .WithEnvironment("JwtSetting__SigningKey", jwtSigningKey)
    .WithEnvironment("R2__AccessKeyId", r2AccessKeyId)
    .WithEnvironment("R2__SecretKey", r2SecretKey)
    .WithEnvironment("R2__AccountId", r2AccountId)
    .WithEnvironment("R2__BucketName", r2Bucket)
    .WithEnvironment("Stripe__SecretKey", stripeSecretKey)
    .WithEnvironment("Stripe__WebhookSecret", stripeWebhookSecret)
    .WithEnvironment("Stripe__StarterPriceId", stripeStarterPriceId)
    .WithEnvironment("Stripe__ProPriceId", stripeProPriceId)
    .WithEnvironment("Stripe__UnlimitedPriceId", stripeUnlimitedPriceId)
    .WithEnvironment("Stripe__WebBaseUrl", "")
    .WithEnvironment("Resend__ApiKey", resendApiKey);

// Gateway must be declared before setting gateway-relative env vars on webapi.
// The gateway is a pure YARP proxy — it needs no parameters of its own;
// service discovery (https+http://webapi, https+http://webapp) handles routing in dev.
var apiGateway = builder.AddProject<Projects.StreamCircle_App_Gateway>("api-gateway")
    .WithReference(webapi)
    .WaitFor(webapi);

webapi.WithEnvironment("AppSettings__ShortUrlBase", apiGateway.GetEndpoint("https"));

builder.AddProject<Projects.StreamCircle_App_Web>("webapp")
    .WithReference(webapi)        // injects services__webapi__* for service discovery
    .WithReference(apiGateway)
    .WaitFor(apiGateway)
    .WithEnvironment("DataProtection__Key", dpKey)
    // Use the webapi's plain HTTP endpoint for server-to-server calls in dev.
    // https+http:// triggers SSL (CRL checks on Windows hang ~10s) → use http:// directly.
    // In production, ApiGateway__BaseUrl is set to http://webapi:8080 via docker-compose.
    .WithEnvironment("ApiGateway__BaseUrl", webapi.GetEndpoint("http"))
    .WithExternalHttpEndpoints();



builder.Build().Run();
