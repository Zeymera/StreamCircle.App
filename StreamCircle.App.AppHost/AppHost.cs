var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("StreamCircle");

// Sensitive — value comes from AppHost user secrets in dev, env var / Key Vault in prod.
// dotnet user-secrets set "Parameters:jwt-signing-key" "your-32-char-secret" --project StreamCircle.App.AppHost
var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

// Cloudflare R2 config (S3-compatible) — set via AppHost user secrets:
// dotnet user-secrets set "Parameters:r2-access-key-id" "YOUR_R2_ACCESS_KEY_ID"   --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:r2-secret-key"    "YOUR_R2_SECRET_KEY"      --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:r2-account-id"    "94828e91ca77b394ef1d5e681c353528" --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:r2-bucket"        "streamcircle-media"      --project StreamCircle.App.AppHost
var r2AccessKeyId = builder.AddParameter("r2-access-key-id", secret: true);
var r2SecretKey   = builder.AddParameter("r2-secret-key",    secret: true);
var r2AccountId   = builder.AddParameter("r2-account-id",    secret: false);
var r2Bucket      = builder.AddParameter("r2-bucket",        secret: false);

// Stripe — set via AppHost user secrets:
// dotnet user-secrets set "Parameters:stripe-secret-key"        "sk_test_..."  --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:stripe-webhook-secret"    "whsec_..."    --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:stripe-starter-price-id"  "price_..."    --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:stripe-pro-price-id"      "price_..."    --project StreamCircle.App.AppHost
// dotnet user-secrets set "Parameters:stripe-unlimited-price-id" "price_..."   --project StreamCircle.App.AppHost
var stripeSecretKey       = builder.AddParameter("stripe-secret-key",         secret: true);
var stripeWebhookSecret   = builder.AddParameter("stripe-webhook-secret",     secret: true);
var stripeStarterPriceId  = builder.AddParameter("stripe-starter-price-id",   secret: false);
var stripeProPriceId      = builder.AddParameter("stripe-pro-price-id",       secret: false);
var stripeUnlimitedPriceId = builder.AddParameter("stripe-unlimited-price-id", secret: false);

// Data Protection key — generate once: openssl rand -base64 64 | tr -d '\n'
// dotnet user-secrets set "Parameters:dp-key" "YOUR_KEY" --project StreamCircle.App.AppHost
var dpKey = builder.AddParameter("dp-key", secret: true);

// webapp is declared first so its endpoint can be passed to webapi below.
// No circular WaitFor — webapi does not wait for webapp, it just knows its URL.
var webapp = builder.AddProject<Projects.StreamCircle_App_Web>("webapp")
    .WithEnvironment("DataProtection__Key", dpKey)
    .WithExternalHttpEndpoints();

var webapi = builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithEnvironment("JwtSetting__SigningKey", jwtSigningKey)
    .WithEnvironment("R2__AccessKeyId", r2AccessKeyId)
    .WithEnvironment("R2__SecretKey",   r2SecretKey)
    .WithEnvironment("R2__AccountId",   r2AccountId)
    .WithEnvironment("R2__BucketName",  r2Bucket)
    // Dev: Aspire injects the webapp's actual HTTPS URL so short URLs point to the right host.
    // Prod: override AppSettings__ShortUrlBase with https://stream.app via env var / Key Vault.
    .WithEnvironment("AppSettings__ShortUrlBase",     webapp.GetEndpoint("https"))
    .WithEnvironment("Stripe__SecretKey",             stripeSecretKey)
    .WithEnvironment("Stripe__WebhookSecret",         stripeWebhookSecret)
    .WithEnvironment("Stripe__StarterPriceId",        stripeStarterPriceId)
    .WithEnvironment("Stripe__ProPriceId",            stripeProPriceId)
    .WithEnvironment("Stripe__UnlimitedPriceId",      stripeUnlimitedPriceId)
    .WithEnvironment("Stripe__WebBaseUrl",            webapp.GetEndpoint("https"));

var apiGateway = builder.AddProject<Projects.StreamCircle_App_Gateway>("api-gateway")
    .WithReference(webapi)
    .WithReference(webapp);

webapp.WithReference(webapi).WaitFor(apiGateway);


builder.Build().Run();
