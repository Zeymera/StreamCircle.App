namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IEmailService
{
    Task SendPasswordResetAsync(string toEmail, string firstName, string resetLink, CancellationToken ct = default);
}
