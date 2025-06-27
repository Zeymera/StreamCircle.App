using StreamCircle.App.ServiceDefaults;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.MigrationService;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddHostedService<MigrationWorker>();

builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddSource(MigrationWorker.ActivitySourceName));
builder.AddNpgsqlDbContext<AppDbContext>("StreamCircle");
var host = builder.Build();
host.Run();
