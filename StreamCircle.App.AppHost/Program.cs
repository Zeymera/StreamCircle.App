using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StreamCircle.App.AppHost.DbConnectionString;

var builder = DistributedApplication.CreateBuilder(args);

builder.Services.Configure<DbSetting>(options => builder.Configuration.GetSection("DbSetting").Bind(options));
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

builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(streamCircleDatabase)
    .WithEnvironment("DB__PROVIDER", dbSetting.Value.Provider)
    .WithEnvironment("DB__NAME", dbSetting.Value.Database)
    .WaitForCompletion(migrations);


builder.Build().Run();
