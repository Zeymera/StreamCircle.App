using StreamCircle.App.Domain.AppSettings;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddOpenApi();

builder.Services.Configure<DbSettings>(options =>
builder.Configuration.GetSection("DbSettings").Bind(options));

builder.Services.AddInfrastructure();
var app = builder.Build();
app.MapDefaultEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseHttpsRedirection();
app.Run();

