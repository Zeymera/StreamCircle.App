namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IEmailService
{
    Task SendWelcomeEmailAsync(string toEmail, string firstName, string langCode, string baseUrl, CancellationToken ct = default);

    Task SendPasswordResetAsync(string toEmail, string firstName, string resetLink, string langCode, CancellationToken ct = default);

    Task SendEmailVerificationAsync(string toEmail, string firstName, string verificationLink, string code, string langCode, CancellationToken ct = default);

    Task SendEventShareLinkAsync(string toEmail, string eventName, string eventHeader,
        string uploadUrl, string langCode, CancellationToken ct = default);

    Task SendContactFormAsync(string firstName, string lastName, string fromEmail,
        string topic, string message, CancellationToken ct = default);

    Task SendArchiveReminderAsync(string toEmail, string firstName, string eventName,
        int fileCount, int daysUntilArchive, string dashboardUrl, string langCode,
        CancellationToken ct = default);

    Task SendAccountDeletedAsync(string toEmail, string firstName, string langCode, CancellationToken ct = default);

    Task SendEventPassActivatedAsync(string toEmail, string firstName, string eventName,
        string dashboardUrl, string langCode, CancellationToken ct = default);

    Task SendEventDeletedRefundAsync(string toEmail, string firstName, string eventName,
        string langCode, CancellationToken ct = default);

    Task SendRefundProcessedAsync(string toEmail, string firstName, string eventName,
        decimal amount, string currency, string langCode, CancellationToken ct = default);
}
