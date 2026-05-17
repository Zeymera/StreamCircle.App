using FluentValidation;

namespace StreamCircle.App.WebApi.Extensions;

internal static class ValidatorExtension
{
    public static IServiceCollection SetupValidators(this IServiceCollection services)
    {
        services.AddScoped<IValidator<Contracts.Auths.Requests.LoginRequest>, Validators.LoginRequestValidator>();
        services.AddScoped<IValidator<Contracts.Users.Requests.RegisterRequest>, Validators.RegisterRequestValidator>();
        services.AddScoped<IValidator<Contracts.Auths.Requests.PasswordChangeRequest>, Validators.PasswordChangeRequestValidator>();
        services.AddScoped<IValidator<Contracts.Events.Requests.CreateEventRequest>, Validators.CreateEventRequestValidator>();
        services.AddScoped<IValidator<Contracts.Events.Requests.UpdateEventRequest>, Validators.UpdateEventRequestValidator>();
        services.AddScoped<IValidator<Contracts.Users.Requests.ForgotPasswordRequest>, Validators.ForgotPasswordRequestValidator>();
        services.AddScoped<IValidator<Contracts.Users.Requests.ResetPasswordRequest>, Validators.ResetPasswordRequestValidator>();
        return services;
    }
}
