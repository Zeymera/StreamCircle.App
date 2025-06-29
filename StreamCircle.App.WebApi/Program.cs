using Microsoft.AspNetCore.Mvc;
using StreamCircle.App.Application;
using StreamCircle.App.Domain;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Interceptors;
using StreamCircle.App.ServiceDefaults;
using StreamCircle.App.WebApi;
using System.Collections.ObjectModel;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
var dbProvider = builder.Configuration["DB:PROVIDER"]??throw new InvalidOperationException("The environment variable 'DB:PROVIDER' must be set.");
var dbName = builder.Configuration["DB:NAME"]??throw new InvalidOperationException("The environment variable 'DB__NAME' must be set.");
var dbConnectionString = builder.Configuration[$"ConnectionStrings:{dbName}"] ??throw new InvalidOperationException("The environment variable 'CONNECTION__STRING' must be set.");
builder.Services.AddInfrastructure(dbConnectionString);
builder.Services.AddKeyedScoped<Collection<EntityAuditMap>>("Audit", (_, _) => []);
var app = builder.Build();
app.MapDefaultEndpoints();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.UseHttpsRedirection();

app.MapPost("/async-users", async ([FromServices] AppDbContext dbContext, [FromBody] CreateUserRequest r) =>
{
    User user = new(r.Email, r.FirstName, r.LastName);
    dbContext.UserSet.Add(user);
    await dbContext.SaveChangesAsync();
    return Results.Created($"/users/{user.Key}", user);
});
app.MapPost("/users", ([FromServices] AppDbContext dbContext, [FromBody] CreateUserRequest r) =>
{
    User user = new(r.Email, r.FirstName, r.LastName);
    dbContext.UserSet.Add(user);
    dbContext.SaveChanges();
    return Results.Created($"/users/{user.Key}", user);
});

app.Run();



