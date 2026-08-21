using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StreamCircle.App.Contracts.Auths.Requests;
using StreamCircle.App.Contracts.Auths.Responses;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.WebApi.Extensions;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Auths;

internal static class AuthenticationEndpointBuilder
{
    private const int RefreshTokenMinutes = 60;

    public static IEndpointRouteBuilder MapAuthenticationEndPoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapPost("/login", Login)
            .WithName("Login")
            .AllowAnonymous()
            .RequireRateLimiting("login")
            .AddEndpointFilter<ValidationFilter<LoginRequest>>()
            .Produces<ApiResponse<LoginResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status401Unauthorized)
            .ProducesProblem(429);

        auth.MapPost("/refresh", Refresh)
            .WithName("RefreshToken")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationFilter<RefreshRequest>>()
            .Produces<ApiResponse<LoginResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status401Unauthorized);

        auth.MapPost("/password-change", PasswordChange)
            .WithName("PasswordChange")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .AddEndpointFilter<ValidationFilter<PasswordChangeRequest>>()
            .Produces(204)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest)
            .Produces<ApiResponse<object?>>(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", Logout)
            .WithName("Logout")
            .AllowAnonymous()
            .Produces(204);

        auth.MapPost("/external-login", ExternalLogin)
            .WithName("ExternalLogin")
            .AllowAnonymous()
            .Produces<ApiResponse<LoginResponse>>()
            .Produces<ApiResponse<object?>>(StatusCodes.Status401Unauthorized);

        auth.MapPost("/forgot-password", ForgotPassword)
            .WithName("ForgotPassword")
            .AllowAnonymous()
            .RequireRateLimiting("forgot-password")
            .AddEndpointFilter<ValidationFilter<ForgotPasswordRequest>>()
            .Produces<ApiResponse<string>>(StatusCodes.Status200OK)
            .ProducesProblem(429);

        auth.MapPost("/reset-password", ResetPassword)
            .WithName("ResetPassword")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationFilter<ResetPasswordRequest>>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        auth.MapPost("/verify-email", VerifyEmail)
            .WithName("VerifyEmail")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationFilter<VerifyEmailRequest>>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        auth.MapPost("/verify-email-code", VerifyEmailCode)
            .WithName("VerifyEmailCode")
            .AllowAnonymous()
            .RequireRateLimiting("verify-email-code")
            .AddEndpointFilter<ValidationFilter<VerifyEmailCodeRequest>>()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(429);

        auth.MapPost("/resend-verification", ResendVerification)
            .WithName("ResendVerification")
            .AllowAnonymous()
            .RequireRateLimiting("resend-verification")
            .AddEndpointFilter<ValidationFilter<ResendVerificationRequest>>()
            .Produces<ApiResponse<string>>(StatusCodes.Status200OK)
            .ProducesProblem(429);

        return app;
    }

    // ── POST /api/auth/login ──────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<LoginResponse>>, JsonHttpResult<ApiResponse<object?>>>> Login(
        LoginRequest request,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        var emailHash = crypto.Hash(request.EmailAddress);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);

        if (user is null || !user.HasPassword || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Login failed — invalid credentials for email {Email}.", request.EmailAddress.MaskEmail());
            return ApiUnauthorized("invalid_credentials", "Invalid email or password.");
        }

        if (!user.IsEmailVerified)
        {
            logger.LogWarning("Login blocked for user {UserId} — email not verified.", user.Id);
            return ApiForbidden("email_not_verified", "Please verify your email address before logging in.");
        }

        var now = time.GetUtcNow();
        user.RecordLogin(now);

        await db.RefreshTokenSet
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, now.UtcDateTime), ct);

        var rawRefreshToken = JwtTokenService.GenerateRefreshToken();
        var newSession = RefreshToken.Create(
            user.Id,
            JwtTokenService.HashRefreshToken(rawRefreshToken),
            now.UtcDateTime.AddDays(RefreshTokenMinutes),
            time);
        db.RefreshTokenSet.Add(newSession);

        var (token, expiresAt) = tokenService.GenerateToken(newSession.SessionId, user);
        var isAdmin = await IsAdminAsync(db, user.Id, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("User {UserId} logged in successfully. Session {SessionId}. IsAdmin={IsAdmin}.",
            user.Id, newSession.SessionId, isAdmin);

        return ApiOk(BuildResponse(token, rawRefreshToken, expiresAt, user, isAdmin));
    }

    // ── POST /api/auth/refresh ────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<LoginResponse>>, JsonHttpResult<ApiResponse<object?>>>> Refresh(
        RefreshRequest request,
        AppDbContext db,
        JwtTokenService tokenService,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger    = loggerFactory.CreateLogger("Auth");
        var tokenHash = JwtTokenService.HashRefreshToken(request.RefreshToken);

        var existing = await db.RefreshTokenSet
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        var now = time.GetUtcNow();
        if (existing is null || !existing.IsActive(now))
        {
            logger.LogWarning("Token refresh failed — token not found or already revoked.");
            return ApiUnauthorized("invalid_refresh_token", "The refresh token is invalid or has expired.");
        }

        existing.Revoke(now);
        var user = await db.UserSet.FindAsync([existing.UserId], ct);
        if (user is null)
        {
            logger.LogWarning("Token refresh failed — user {UserId} not found.", existing.UserId);
            return ApiUnauthorized("invalid_refresh_token", "The refresh token is invalid or has expired.");
        }

        var rawRefreshToken = JwtTokenService.GenerateRefreshToken();
        var newSession = RefreshToken.Create(
            existing.UserId,
            JwtTokenService.HashRefreshToken(rawRefreshToken),
            now.UtcDateTime.AddDays(RefreshTokenMinutes),
            time);
        db.RefreshTokenSet.Add(newSession);

        var (newToken, expiresAt) = tokenService.GenerateToken(newSession.SessionId, user);
        var isAdmin = await IsAdminAsync(db, user.Id, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Token refreshed for user {UserId}. New session {SessionId}.",
            user.Id, newSession.SessionId);

        return ApiOk(BuildResponse(newToken, rawRefreshToken, expiresAt, user, isAdmin));
    }

    // ── POST /api/auth/password-change ────────────────────────────────────────
    private static async Task<Results<NoContent, BadRequest<ApiResponse<object?>>, JsonHttpResult<ApiResponse<object?>>>> PasswordChange(
        PasswordChangeRequest request,
        AppDbContext db,
        ICurrentUserService currentUser,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");
        var ctx    = await currentUser.ResolveAsync(ct);
        var user   = await db.UserSet.FindAsync([ctx.Id.Value], ct);
        if (user is null)
        {
            logger.LogWarning("Password change rejected — user {UserId} not found.", ctx.Id.Value);
            return ApiUnauthorized("unauthorized", "User not found.");
        }

        if (!user.HasPassword)
        {
            logger.LogWarning("Password change rejected — user {UserId} signed in via {Provider}, has no local password.", ctx.Id.Value, user.AuthProvider);
            return ApiBadRequest("password_change_unavailable",
                $"Your account uses {user.AuthProvider} sign-in. Password change is not available.",
                new() { ["provider"] = user.AuthProvider.ToString() });
        }

        if (!PasswordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            logger.LogWarning("Password change failed for user {UserId} — incorrect current password.", user.Id);
            return ApiUnauthorized("invalid_credentials", "Invalid email or password.");
        }

        user.UpdatePassword(PasswordHasher.Hash(request.NewPassword));
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Password changed for user {UserId}.", user.Id);
        return TypedResults.NoContent();
    }

    // ── POST /api/auth/logout ─────────────────────────────────────────────────
    private static async Task<NoContent> Logout(
        LogoutRequest? request,
        AppDbContext db,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            var tokenHash = JwtTokenService.HashRefreshToken(request.RefreshToken);
            var revokeNow = time.GetUtcNow().UtcDateTime;
            var affected = await db.RefreshTokenSet
                .Where(t => t.TokenHash == tokenHash && t.RevokedAt == null)
                .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, revokeNow), ct);

            logger.LogInformation("Logout: {Count} refresh token(s) revoked.", affected);
        }
        else
        {
            logger.LogDebug("Logout called with no refresh token.");
        }

        return TypedResults.NoContent();
    }

    // ── POST /api/auth/external-login ─────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<LoginResponse>>, JsonHttpResult<ApiResponse<object?>>>> ExternalLogin(
        ExternalLoginRequest request,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        TimeProvider time,
        IHttpClientFactory httpClientFactory,
        IServiceScopeFactory scopeFactory,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            logger.LogWarning("External login rejected — email missing.");
            return ApiUnauthorized("email_missing", "Email is required for external login.");
        }

        var emailHash = crypto.Hash(request.Email);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);

        if (user is null)
        {
            // Split "First Last" → first=First, last=Last; single token → first=token, last=""
            var rawName   = request.DisplayName?.Trim() ?? "";
            var spaceIdx  = rawName.IndexOf(' ', StringComparison.Ordinal);
            var firstName = spaceIdx > 0 ? rawName[..spaceIdx].Trim()    : rawName;
            var lastName  = spaceIdx > 0 ? rawName[(spaceIdx + 1)..].Trim() : "";

            // Fall back to email prefix if name is empty
            if (string.IsNullOrEmpty(firstName))
                firstName = request.Email.Split('@')[0];

            user = User.Create(request.Email, emailHash, firstName, lastName, request.Provider, request.Lang, request.TimeZoneId);
            // The OAuth provider (Google/Facebook) already verified this email address,
            // so there's nothing for our own verification flow to add here.
            user.VerifyEmail(time.GetUtcNow());
            db.UserSet.Add(user);
            await db.SaveChangesAsync(ct);
            logger.LogInformation(
                "External login: new user auto-created via {Provider}. UserId={UserId} Email={Email}.",
                request.Provider, user.Id, request.Email.MaskEmail());
        }

        var extNow = time.GetUtcNow();
        user.RecordLogin(extNow);

        // Download and store profile photo on first login if user has no avatar yet
        if (user.AvatarData is null && request.AvatarUrl is not null)
            _ = DownloadAndSaveAvatarAsync(scopeFactory, user.Id, request.AvatarUrl.ToString(), httpClientFactory, logger);

        await db.RefreshTokenSet
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, extNow.UtcDateTime), ct);

        var rawRefreshToken = JwtTokenService.GenerateRefreshToken();
        var newSession = RefreshToken.Create(
            user.Id,
            JwtTokenService.HashRefreshToken(rawRefreshToken),
            extNow.UtcDateTime.AddDays(RefreshTokenMinutes),
            time);
        db.RefreshTokenSet.Add(newSession);

        var (token, expiresAt) = tokenService.GenerateToken(newSession.SessionId, user);
        var isAdmin = await IsAdminAsync(db, user.Id, ct);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("External login ({Provider}) succeeded for user {UserId}.", request.Provider, user.Id);
        return ApiOk(BuildResponse(token, rawRefreshToken, expiresAt, user, isAdmin));
    }

    // ── Background: download OAuth profile photo and persist to DB ────────────
    // This runs fire-and-forget (not awaited) after the response has been built, so the
    // request's scoped AppDbContext may already be disposed by the time the HTTP download
    // finishes. We resolve a fresh AppDbContext from a new DI scope instead of taking one
    // as a parameter, so this background work has its own lifetime independent of the request.
    private static async Task DownloadAndSaveAvatarAsync(
        IServiceScopeFactory scopeFactory, int userId, string url,
        IHttpClientFactory httpClientFactory, ILogger logger)
    {
        try
        {
            using var http    = httpClientFactory.CreateClient();
            var bytes         = await http.GetByteArrayAsync(new Uri(url));
            var contentType   = url.Contains(".png", StringComparison.OrdinalIgnoreCase)
                                ? "image/png" : "image/jpeg";

            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var affected = await db.UserSet
                .Where(u => u.Id == userId && u.AvatarData == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.AvatarData,        bytes)
                    .SetProperty(u => u.AvatarContentType, contentType));

            if (affected > 0)
                logger.LogInformation("Avatar downloaded and stored for user {UserId}.", userId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to download OAuth avatar for user {UserId}.", userId);
        }
    }

    // ── POST /api/auth/forgot-password ────────────────────────────────────────
    private static async Task<Ok<ApiResponse<string>>> ForgotPassword(
        ForgotPasswordRequest request,
        HttpContext ctx,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        IEmailService emailService,
        IConfiguration configuration,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        var emailHash = crypto.Hash(request.EmailAddress);
        var user = await db.UserSet.AsNoTracking()
            .Where(u => u.EmailHash == emailHash)
            .Select(s => new { s.Id, s.EmailAddress, s.FirstName, s.LangCode, s.HasPassword })
            .FirstOrDefaultAsync(ct);

        if (user is not null && user.HasPassword)
        {
            var token     = tokenService.GeneratePasswordResetToken(user.EmailAddress);
            var baseUrl   = BuildBaseUrl(ctx, configuration);
            var resetLink = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(token)}&lang={Uri.EscapeDataString(user.LangCode)}";

            await emailService.SendPasswordResetAsync(user.EmailAddress, user.FirstName, resetLink, user.LangCode, ct);
            logger.LogInformation("Password reset email queued for user {UserId} to {BaseUrl}.", user.Id, baseUrl);
        }
        else
        {
            logger.LogDebug("Forgot-password request for unknown or password-less account: {MaskedEmail}.",
                request.EmailAddress.MaskEmail());
        }

        return ApiOk("If that email address is registered, a reset link has been sent.");
    }

    // ── POST /api/auth/reset-password ─────────────────────────────────────────
    private static async Task<Results<NoContent, BadRequest<ApiResponse<object?>>>> ResetPassword(
        ResetPasswordRequest request,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        var email = tokenService.ValidatePasswordResetToken(request.Token, logger);
        if (email is null)
        {
            logger.LogWarning("Password reset rejected — invalid or expired token.");
            return ApiBadRequest("reset_link_invalid", "The reset link is invalid or has expired.");
        }

        var emailHash = crypto.Hash(email);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);
        if (user is null)
        {
            logger.LogWarning("Password reset rejected — no user found for token email {MaskedEmail}.",
                email.MaskEmail());
            return ApiBadRequest("reset_link_invalid", "The reset link is invalid or has expired.");
        }

        user.UpdatePassword(PasswordHasher.Hash(request.NewPassword));

        var resetNow = time.GetUtcNow().UtcDateTime;
        await db.RefreshTokenSet
            .Where(t => t.UserId == user.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, resetNow), ct);

        await db.SaveChangesAsync(ct);

        logger.LogInformation("Password reset completed for user {UserId}. All sessions revoked.", user.Id);
        return TypedResults.NoContent();
    }

    // ── POST /api/auth/verify-email ───────────────────────────────────────────
    // Verifies via the link in the email (a self-contained, signed JWT — no DB lookup needed to validate it).
    private static async Task<Results<NoContent, BadRequest<ApiResponse<object?>>>> VerifyEmail(
        VerifyEmailRequest request,
        HttpContext ctx,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        IEmailService emailService,
        IConfiguration configuration,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        var email = tokenService.ValidateEmailVerificationToken(request.Token, logger);
        if (email is null)
        {
            logger.LogWarning("Email verification rejected — invalid or expired token.");
            return ApiBadRequest("verification_link_invalid", "The verification link is invalid or has expired.");
        }

        var emailHash = crypto.Hash(email);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);
        if (user is null)
        {
            logger.LogWarning("Email verification rejected — no user found for token email {MaskedEmail}.", email.MaskEmail());
            return ApiBadRequest("verification_link_invalid", "The verification link is invalid or has expired.");
        }

        if (!user.IsEmailVerified)
        {
            user.VerifyEmail(time.GetUtcNow());
            await db.SaveChangesAsync(ct);

            var baseUrl = BuildBaseUrl(ctx, configuration);
            await emailService.SendWelcomeEmailAsync(user.EmailAddress, user.FirstName, user.LangCode, baseUrl, ct);
            logger.LogInformation("Email verified via link for user {UserId}.", user.Id);
        }

        return TypedResults.NoContent();
    }

    // ── POST /api/auth/verify-email-code ──────────────────────────────────────
    // Verifies via the 6-digit code from the same email — needs a DB lookup since the
    // code isn't self-contained (short OTPs can't safely embed their own signature).
    private static async Task<Results<NoContent, BadRequest<ApiResponse<object?>>>> VerifyEmailCode(
        VerifyEmailCodeRequest request,
        HttpContext ctx,
        AppDbContext db,
        IEmailCryptoService crypto,
        IEmailService emailService,
        IConfiguration configuration,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");
        var now    = time.GetUtcNow();

        var emailHash = crypto.Hash(request.EmailAddress);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);
        if (user is null)
        {
            logger.LogWarning("Email code verification rejected — unknown email {MaskedEmail}.", request.EmailAddress.MaskEmail());
            return ApiBadRequest("verification_code_invalid", "The verification code is invalid or has expired.");
        }

        // Already verified (e.g. the user clicked the link first) — treat as success.
        if (user.IsEmailVerified)
            return TypedResults.NoContent();

        var record = await db.EmailVerificationCodeSet
            .Where(c => c.UserId == user.Id && c.ConsumedAt == null)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (record is null || !record.IsUsable(now))
        {
            logger.LogWarning("Email code verification rejected for user {UserId} — no usable code.", user.Id);
            return ApiBadRequest("verification_code_invalid", "The verification code is invalid or has expired.");
        }

        if (EmailVerificationCodeGenerator.HashCode(request.Code) != record.CodeHash)
        {
            record.RegisterFailedAttempt();
            await db.SaveChangesAsync(ct);
            logger.LogWarning("Email code verification failed for user {UserId} — incorrect code (attempt {Attempt}).",
                user.Id, record.AttemptCount);
            return ApiBadRequest("verification_code_invalid", "The verification code is invalid or has expired.");
        }

        record.Consume(now);
        user.VerifyEmail(now);
        await db.SaveChangesAsync(ct);

        var baseUrl = BuildBaseUrl(ctx, configuration);
        await emailService.SendWelcomeEmailAsync(user.EmailAddress, user.FirstName, user.LangCode, baseUrl, ct);

        logger.LogInformation("Email verified via code for user {UserId}.", user.Id);
        return TypedResults.NoContent();
    }

    // ── POST /api/auth/resend-verification ────────────────────────────────────
    private static async Task<Ok<ApiResponse<string>>> ResendVerification(
        ResendVerificationRequest request,
        HttpContext ctx,
        AppDbContext db,
        JwtTokenService tokenService,
        IEmailCryptoService crypto,
        IEmailService emailService,
        IConfiguration configuration,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Auth");

        var emailHash = crypto.Hash(request.EmailAddress);
        var user = await db.UserSet.FirstOrDefaultAsync(u => u.EmailHash == emailHash, ct);

        if (user is not null && !user.IsEmailVerified)
        {
            var baseUrl = BuildBaseUrl(ctx, configuration);
            await EmailVerificationIssuer.IssueAsync(db, tokenService, emailService, time, user, baseUrl, ct);
            logger.LogInformation("Verification email re-queued for user {UserId}.", user.Id);
        }
        else
        {
            logger.LogDebug("Resend-verification request for unknown or already-verified account: {MaskedEmail}.",
                request.EmailAddress.MaskEmail());
        }

        return ApiOk("If that email address is registered and not yet verified, a new verification email has been sent.");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static LoginResponse BuildResponse(string token, string refreshToken, DateTime expiresAt, User user, bool isAdmin) =>
        new(Token: token, RefreshToken: refreshToken,
            EmailAddress: user.EmailAddress, DisplayName: user.DisplayName, ExpiresAt: expiresAt,
            TimeZoneId: user.TimeZoneId, IsAdmin: isAdmin);

    private static Task<bool> IsAdminAsync(AppDbContext db, int userId, CancellationToken ct) =>
        db.UserRoleSet.AnyAsync(ur => ur.UserId == userId && ur.Role.Name == Role.Admin, ct);

    // Build the user-facing base URL (e.g. https://streamcircle.app) used for email links.
    // The webapp service calls the API internally over http://webapi:8080, so the API can't
    // see the original host. The webapp forwards it via X-Original-Host / X-Original-Scheme.
    // Falls back to AppSettings:ShortUrlBase, then to the default domain.
    private static string BuildBaseUrl(HttpContext ctx, IConfiguration configuration)
    {
        // Take only the FIRST value of each header. If the webapp ever forwards the
        // header twice (e.g. AuthApiClient + ApiTokenHandler), HttpClient joins them
        // as "value1, value2"; building a URL from that produces garbage like
        // "http, https://streamcircle.app, webapp:8080/reset-password".
        var host   = FirstHeaderValue(ctx.Request.Headers["X-Original-Host"].ToString());
        var scheme = FirstHeaderValue(ctx.Request.Headers["X-Original-Scheme"].ToString());

        if (!string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(scheme))
            return $"{scheme}://{host}".TrimEnd('/');

        return (configuration["AppSettings:ShortUrlBase"] ?? "https://streamcircle.app").TrimEnd('/');
    }

    private static string FirstHeaderValue(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var comma = raw.IndexOf(',', StringComparison.Ordinal);
        return (comma < 0 ? raw : raw[..comma]).Trim();
    }
}
