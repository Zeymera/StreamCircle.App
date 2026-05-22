namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IEmailService
{
    Task SendPasswordResetAsync(string toEmail, string firstName, string resetLink, CancellationToken ct = default);

    Task SendEventShareLinkAsync(string toEmail, string eventName, string eventHeader,
        string uploadUrl, string langCode, CancellationToken ct = default);
}
