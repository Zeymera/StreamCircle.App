using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

// Shared by /api/users/register and /api/auth/resend-verification — both need to
// mint a fresh code + link pair and email it to the user the same way.
internal static class EmailVerificationIssuer
{
    public static async Task IssueAsync(
        AppDbContext db, JwtTokenService tokenService, IEmailService emailService,
        TimeProvider time, User user, string baseUrl, CancellationToken ct)
    {
        var now  = time.GetUtcNow();
        var code = EmailVerificationCodeGenerator.GenerateCode();

        db.EmailVerificationCodeSet.Add(EmailVerificationCode.Create(
            user.Id, EmailVerificationCodeGenerator.HashCode(code), now.UtcDateTime.AddHours(24), time));
        await db.SaveChangesAsync(ct);

        var token = tokenService.GenerateEmailVerificationToken(user.EmailAddress);
        var verificationLink = $"{baseUrl.TrimEnd('/')}/verify-email?token={Uri.EscapeDataString(token)}&lang={Uri.EscapeDataString(user.LangCode)}";

        await emailService.SendEmailVerificationAsync(user.EmailAddress, user.FirstName, verificationLink, code, user.LangCode, ct);
    }
}
