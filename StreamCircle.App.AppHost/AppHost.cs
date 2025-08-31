using Aspire.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StreamCircle.App.Configuration;

var builder = DistributedApplication.CreateBuilder(args);


builder.Services.Configure<DbSetting>(options => builder.Configuration.GetSection("DbSetting").Bind(options));
builder.Services.Configure<JwtSetting>(options => builder.Configuration.GetSection("JwtSetting").Bind(options));
var dbSetting = builder.Services.BuildServiceProvider().GetRequiredService<IOptions<DbSetting>>();

var username = builder.AddParameter("username", dbSetting.Value.UserName, secret: true);
var password = builder.AddParameter("password", dbSetting.Value.Password, secret: true);

var postgres = builder.AddPostgres("postgres", username, password, dbSetting.Value.Port)
.WithPgWeb();
//.WithDataBindMount(source: @"D:\PostgreSQL\Data", isReadOnly: false);

var streamCircleDatabase = postgres.AddDatabase(dbSetting.Value.Database);

var migrations = builder.AddProject<Projects.StreamCircle_App_MigrationService>("migrations")
    .WithReference(postgres)
    .WithReference(streamCircleDatabase)
    .WithEnvironment("DB__PROVIDER", dbSetting.Value.Provider)
    .WithEnvironment("DB__NAME", dbSetting.Value.Database)
    .WaitFor(streamCircleDatabase);

var jwtSetting = builder.Services.BuildServiceProvider().GetRequiredService<IOptions<JwtSetting>>();

var webApi = builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(streamCircleDatabase)
    .WithEnvironment("DB__PROVIDER", dbSetting.Value.Provider)
    .WithEnvironment("DB__NAME", dbSetting.Value.Database)
    .WithEnvironment("JwtSetting__Secret", jwtSetting.Value.Secret)
    .WithEnvironment("JwtSetting__Issuer", jwtSetting.Value.Issuer)
    .WithEnvironment("JwtSetting__Audience", jwtSetting.Value.Audience)
    .WaitForCompletion(migrations);

builder.AddProject<Projects.StreamCircle_App_Web>("webapp");

builder.Build().Run();
