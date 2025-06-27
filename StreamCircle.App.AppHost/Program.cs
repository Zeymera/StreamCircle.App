var builder = DistributedApplication.CreateBuilder(args);
var username = builder.AddParameter("username", "postgres", secret: true);
var password = builder.AddParameter("password", "123456", secret: true);

var postgres = builder.AddPostgres("postgres", username, password)
   .WithPgWeb()
   .AddDatabase("StreamCircle");


var migrations = builder.AddProject<Projects.StreamCircle_App_MigrationService>("migrations")
    .WithReference(postgres)
    .WaitFor(postgres);

builder.AddProject<Projects.StreamCircle_App_WebApi>("webapi")
    .WithReference(postgres)
    .WithReference(migrations)
    .WaitForCompletion(migrations);


builder.Build().Run();
