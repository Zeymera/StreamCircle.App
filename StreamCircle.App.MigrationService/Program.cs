using StreamCircle.App.Infrastructure;
using StreamCircle.App.MigrationService;
using StreamCircle.App.ServiceDefaults;
var builder = Host.CreateApplicationBuilder(args);
var dbName = builder.Configuration["DB:NAME"]??throw new InvalidOperationException("The environment variable 'DB__NAME' must be set.");

builder.AddServiceDefaults();
builder.Services.AddHostedService<MigrationWorker>();
builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddSource(MigrationWorker.ActivitySourceName));
builder.AddNpgsqlDbContext<AppDbContext>(dbName);
var host = builder.Build();
host.Run();
