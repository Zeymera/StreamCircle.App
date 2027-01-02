using StreamCircle.App.Domain.Emails;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;
using StreamCircle.App.WebApi.Services.Emails;

namespace StreamCircle.App.WebApi.Services;

internal sealed class OutboxEmailService(AppDbContext dbContext, TimeProvider timeProvider) : IEmailService
{
    private const string From             = "Stream Circle <noreply@streamcircle.app>";
    private const string ContactRecipient = "support@streamcircle.app";

    public Task SendWelcomeEmailAsync(string toEmail, string firstName, string langCode, string baseUrl, CancellationToken ct = default)
    {
        var (subject, htmlBody) = WelcomeEmailTemplate.Build(firstName, langCode, baseUrl);

        var email = OutboxEmail.Create(
            from: From,
            to: toEmail,
            subject: subject,
            htmlBody: htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendPasswordResetAsync(string toEmail, string firstName, string resetLink, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = PasswordResetEmailTemplate.Build(firstName, resetLink, langCode);

        var email = OutboxEmail.Create(
            from: From,
            to: toEmail,
            subject: subject,
            htmlBody: htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendEmailVerificationAsync(string toEmail, string firstName, string verificationLink, string code, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = EmailVerificationTemplate.Build(firstName, verificationLink, code, langCode);

        var email = OutboxEmail.Create(
            from: From,
            to: toEmail,
            subject: subject,
            htmlBody: htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendEventShareLinkAsync(string toEmail, string eventName, string eventHeader,
        string uploadUrl, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = EventShareLinkEmailTemplate.Build(eventName, eventHeader, uploadUrl, langCode);

        var email = OutboxEmail.Create(
            from: From,
            to: toEmail,
            subject: subject,
            htmlBody: htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendContactFormAsync(string firstName, string lastName, string fromEmail,
        string topic, string message, CancellationToken ct = default)
    {
        var (subject, htmlBody) = ContactFormEmailTemplate.Build(firstName, lastName, fromEmail, topic, message);

        var email = OutboxEmail.Create(
            from:      From,
            to:        ContactRecipient,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendArchiveReminderAsync(string toEmail, string firstName, string eventName,
        int fileCount, int daysUntilArchive, string dashboardUrl, string langCode,
        CancellationToken ct = default)
    {
        var (subject, htmlBody) = ArchiveReminderEmailTemplate.Build(
            firstName, eventName, fileCount, daysUntilArchive, dashboardUrl, langCode);

        var email = OutboxEmail.Create(
            from:      From,
            to:        toEmail,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendAccountDeletedAsync(string toEmail, string firstName, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = AccountDeletedEmailTemplate.Build(firstName, langCode);

        var email = OutboxEmail.Create(
            from:      From,
            to:        toEmail,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendEventPassActivatedAsync(string toEmail, string firstName, string eventName,
        string dashboardUrl, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = EventPassActivatedEmailTemplate.Build(firstName, eventName, dashboardUrl, langCode);

        var email = OutboxEmail.Create(
            from:      From,
            to:        toEmail,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendEventDeletedRefundAsync(string toEmail, string firstName, string eventName,
        string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = EventDeletedRefundEmailTemplate.Build(firstName, eventName, langCode);

        var email = OutboxEmail.Create(
            from:      From,
            to:        toEmail,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    public Task SendRefundProcessedAsync(string toEmail, string firstName, string eventName,
        decimal amount, string currency, string langCode, CancellationToken ct = default)
    {
        var (subject, htmlBody) = RefundProcessedEmailTemplate.Build(firstName, eventName, amount, currency, langCode);

        var email = OutboxEmail.Create(
            from:      From,
            to:        toEmail,
            subject:   subject,
            htmlBody:  htmlBody,
            createdAt: timeProvider.GetUtcNow().UtcDateTime);

        return QueueAsync(email, ct);
    }

    private async Task QueueAsync(OutboxEmail email, CancellationToken ct)
    {
        // The send happens later in EmailOutboxProcessorService; it continues the trace of this request (or job run).
        email.SetTraceParent(AppTelemetry.CurrentTraceParent());

        dbContext.OutboxEmailSet.Add(email);
        await dbContext.SaveChangesAsync(ct);
    }
}
