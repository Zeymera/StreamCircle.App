using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using StreamCircle.App.Application;
using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Configuration;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.EndPoints.Auths;
using StreamCircle.App.WebApi.EndPoints.QrCodeGenerators;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();

builder.Services.Configure<JwtSetting>(builder.Configuration.GetSection("JwtSetting"));
var dbProvider = builder.Configuration["DB:PROVIDER"]??throw new InvalidOperationException("The environment variable 'DB:PROVIDER' must be set.");
var dbName = builder.Configuration["DB:NAME"]??throw new InvalidOperationException("The environment variable 'DB__NAME' must be set.");
var dbConnectionString = builder.Configuration[$"ConnectionStrings:{dbName}"] ??throw new InvalidOperationException("The environment variable 'CONNECTION__STRING' must be set.");

builder.Services.AddInfrastructure(dbProvider, dbConnectionString);
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUrlShorterService, UrlShorterService>();
builder.Services.AddScoped<IQrCodeGeneratorService, QrCodeGeneratorService>();
builder.Services.AddCors();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.SaveToken = true;
    if (builder.Environment.IsDevelopment())
        options.RequireHttpsMetadata = false;
    else
        options.RequireHttpsMetadata = true;
    options.TokenValidationParameters = new TokenValidationParameters()
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidAudience =  builder.Configuration["JwtSetting:Audience"],
        ValidIssuer =  builder.Configuration["JwtSetting:Issuer"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["JwtSetting:Secret"]!)),
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.Zero
    };
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors(policy => policy
       .AllowAnyOrigin()
       .AllowAnyHeader()
       .AllowAnyMethod());
}
app.MapDefaultEndpoints();
app.MapAuthenticationEndPoints();
app.MapQrCodeGeneratorEndPoints();
app.MapUserEndPoints();

app.UseHttpsRedirection();

app.Run();



