var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .AddDatabase("StreamCircle");

// Sensitive — value comes from AppHost user secrets in dev, env var / Key Vault in prod.
// dotnet user-secrets set "Parameters:jwt-signing-key" "your-32-char-secret" --project AppHost
var jwtSigningKey = builder.AddParameter("jwt-signing-key", secret: true);

var webapi = builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(postgres)
    .WaitFor(postgres)
    .WithEnvironment("JwtSetting__SigningKey", jwtSigningKey);

builder.AddProject<Projects.StreamCircle_App_Web>("webapp")
    .WithReference(webapi)
    .WaitFor(webapi);

builder.Build().Run();
