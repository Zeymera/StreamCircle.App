using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Common;
using StreamCircle.App.Contracts.Users;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Contracts.Users.Response;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services;
using StreamCircle.App.WebApi.Services.Abstractions;
using static StreamCircle.App.WebApi.Extensions.ApiResultExtensions;

namespace StreamCircle.App.WebApi.EndPoints.Streams.Users;

internal static class UserEndpointBuilder
{
    private const long MaxAvatarBytes = 256 * 1024; // 256 KB

    private static readonly System.Text.Json.JsonSerializerOptions _exportJsonOptions = new()
    {
        WriteIndented = true,
        Encoder       = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void MapUserEndPoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/users");

        users.MapPost("/register", Register)
            .WithName("RegisterUser")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationFilter<RegisterRequest>>()
            .Produces<ApiResponse<UserResponse>>(StatusCodes.Status201Created)
            .Produces<ApiResponse<object?>>(StatusCodes.Status409Conflict)
            .Produces<ApiResponse<object?>>(StatusCodes.Status400BadRequest);

        users.MapGet("/me", GetMe)
            .WithName("GetCurrentUser")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .Produces<ApiResponse<UserProfileResponse>>()
            .Produces<ApiResponse<object?>>(401);

        users.MapPut("/me", UpdateMe)
            .WithName("UpdateCurrentUser")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .Produces<ApiResponse<UserProfileResponse>>()
            .Produces<ApiResponse<object?>>(401);

        users.MapPost("/me/avatar", UploadAvatar)
            .WithName("UploadAvatar")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .DisableAntiforgery()
            .Produces<ApiResponse<UserProfileResponse>>()
            .Produces<ApiResponse<object?>>(400)
            .Produces<ApiResponse<object?>>(401);

        users.MapGet("/me/export", ExportMyData)
            .WithName("ExportUserData")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .Produces(StatusCodes.Status200OK, contentType: "application/json")
            .Produces<ApiResponse<object?>>(401);

        users.MapDelete("/me", DeleteMe)
            .WithName("DeleteCurrentUser")
            .RequireAuthorization()
            .AddEndpointFilter<ResolvedUserFilter>()
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApiResponse<object?>>(401);
    }

    // ── GET /api/users/me ─────────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<UserProfileResponse>>, JsonHttpResult<ApiResponse<object?>>>> GetMe(
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        var user   = await db.UserSet.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);

        if (user is null)
        {
            logger.LogWarning("GetMe: user {UserId} not found.", ctx.Id.Value);
            return ApiUnauthorized("user_not_found", "User not found.");
        }

        logger.LogDebug("GetMe: profile retrieved for user {UserId}.", user.Id);
        return ApiOk(ToProfile(user));
    }

    // ── PUT /api/users/me ─────────────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<UserProfileResponse>>, JsonHttpResult<ApiResponse<object?>>>> UpdateMe(
        UserUpdateRequest request,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        var user   = await db.UserSet.FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
        if (user is null)
        {
            logger.LogWarning("UpdateMe: user {UserId} not found.", ctx.Id.Value);
            return ApiUnauthorized("user_not_found", "User not found.");
        }
        if(!string.IsNullOrEmpty(request.TimeZoneId) && user.TimeZoneId != request.TimeZoneId)
        {
            user.SetTimeZone(request.TimeZoneId);
        }
        user.UpdateDetails(request.FirstName, request.LastName, request.LangCode);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Profile updated for user {UserId}.", user.Id);
        return ApiOk(ToProfile(user));
    }

    // ── POST /api/users/me/avatar ─────────────────────────────────────────────
    private static async Task<Results<Ok<ApiResponse<UserProfileResponse>>, BadRequest<ApiResponse<object?>>, JsonHttpResult<ApiResponse<object?>>>> UploadAvatar(
        IFormFile file,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (file.Length == 0)
        {
            logger.LogDebug("UploadAvatar: empty file rejected for user {UserId}.", ctx.Id.Value);
            return ApiBadRequest("no_file", "No file was provided.");
        }

        if (file.Length > MaxAvatarBytes)
        {
            logger.LogDebug("UploadAvatar: file too large ({Bytes} bytes) for user {UserId}.",
                file.Length, ctx.Id.Value);
            return ApiBadRequest("avatar_too_large", "Avatar must be under 256 KB.",
                new() { ["maxBytes"] = MaxAvatarBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        }

        var mime = file.ContentType.ToLowerInvariant();
        if (!mime.StartsWith("image/", StringComparison.Ordinal))
        {
            logger.LogDebug("UploadAvatar: rejected non-image content type '{Mime}' for user {UserId}.",
                mime, ctx.Id.Value);
            return ApiBadRequest("invalid_avatar_type", "Only image files are allowed.");
        }

        var user = await db.UserSet.FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
        if (user is null)
        {
            logger.LogWarning("UploadAvatar: user {UserId} not found.", ctx.Id.Value);
            return ApiUnauthorized("user_not_found", "User not found.");
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        user.SetAvatar(ms.ToArray(), mime);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Avatar uploaded for user {UserId}. ContentType={Mime} Size={Bytes}.",
            user.Id, mime, ms.Length);
        return ApiOk(ToProfile(user));
    }

    // ── POST /api/users/register ──────────────────────────────────────────────
    private static async Task<Results<Created<ApiResponse<UserResponse>>, Conflict<ApiResponse<object?>>>> Register(
        RegisterRequest request, HttpContext ctx, AppDbContext db, IEmailCryptoService crypto, IEmailService emailService,
        JwtTokenService tokenService, TimeProvider time,
        IConfiguration configuration, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger    = loggerFactory.CreateLogger("Users");
        var emailHash = crypto.Hash(request.EmailAddress);
        var emailExists = await db.UserSet.AnyAsync(u => u.EmailHash == emailHash, ct);
        if (emailExists)
        {
            logger.LogWarning("Register: attempt with already-registered email.");
            return ApiConflict("email_already_exists", "An account with this email already exists.");
        }

        var user = User.Create(request.EmailAddress, emailHash, request.FirstName, request.LastName, request.AuthProvider, request.LangCode, request.TimeZoneId);
        user.SetPassword(PasswordHasher.Hash(request.Password));
        db.UserSet.Add(user);
        await db.SaveChangesAsync(ct);

        // Build base URL from X-Original-Host header forwarded by the webapp (e.g.
        // https://streamcircle.app, https://streamcircle.nl, https://anindapaylas.tr).
        // Take only the FIRST value — if the header is forwarded twice the values come
        // joined as "value1, value2" which would produce a garbage URL.
        // Falls back to AppSettings:ShortUrlBase if header is missing.
        static string FirstValue(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var comma = raw.IndexOf(',', StringComparison.Ordinal);
            return (comma < 0 ? raw : raw[..comma]).Trim();
        }
        var headerHost   = FirstValue(ctx.Request.Headers["X-Original-Host"].ToString());
        var headerScheme = FirstValue(ctx.Request.Headers["X-Original-Scheme"].ToString());
        var baseUrl = (!string.IsNullOrWhiteSpace(headerHost) && !string.IsNullOrWhiteSpace(headerScheme))
            ? $"{headerScheme}://{headerHost}".TrimEnd('/')
            : (configuration["AppSettings:ShortUrlBase"] ?? "https://streamcircle.app").TrimEnd('/');

        // Hard-gated on email verification: the welcome email goes out once they confirm
        // (see AuthenticationEndpointBuilder.VerifyEmail / VerifyEmailCode), not here.
        await EmailVerificationIssuer.IssueAsync(db, tokenService, emailService, time, user, baseUrl, ct);

        logger.LogInformation("User {UserId} registered successfully. Verification email queued to {BaseUrl}.", user.Id, baseUrl);
        return ApiCreated($"/api/users/{user.Id}",
            new UserResponse(user.Id, user.EmailAddress, user.DisplayName));
    }

    // ── GET /api/users/me/export ──────────────────────────────────────────────
    // GDPR Art. 20 (data portability): the user can download a machine-readable
    // copy of their personal data. We emit JSON containing the profile + every
    // event they own + the file metadata. Actual photo bytes aren't included
    // here — they can be pulled from the gallery's ZIP download.
    private static async Task<Results<FileContentHttpResult, JsonHttpResult<ApiResponse<object?>>>> ExportMyData(
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        var user   = await db.UserSet.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
        if (user is null) return ApiUnauthorized("user_not_found", "User not found.");

        var events = await db.EventSet.AsNoTracking()
            .Where(e => e.UserId == ctx.Id.Value)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.EventHeader,
                e.DateTime,
                e.Address,
                e.Description,
                Occasion          = e.Occasion.ToString(),
                Status            = e.Status.ToString(),
                e.FileLimit,
                e.TerminalStatusAt,
                Files = db.StreamCircleItemSet
                    .Where(s => s.EventId == e.Id)
                    .Select(s => new
                    {
                        s.Id,
                        s.Name,
                        s.StoredExtension,
                        s.FileSizeBytes,
                        s.CreatedAt,
                        StreamType = s.StreamType.ToString(),
                    })
                    .ToList(),
            })
            .ToListAsync(ct);

        var export = new
        {
            ExportedAt = DateTime.UtcNow,
            Format     = "streamcircle-user-export/v1",
            Profile = new
            {
                user.Id,
                user.EmailAddress,
                user.FirstName,
                user.LastName,
                user.LangCode,
                user.AuthProvider,
                user.LastLoginAt,
                user.TermsAcceptedAt,
            },
            Events = events,
        };

        var json = System.Text.Json.JsonSerializer.Serialize(export, _exportJsonOptions);

        logger.LogInformation("ExportMyData: served {Bytes} bytes for user {UserId} ({EventCount} events).",
            json.Length, user.Id, events.Count);

        var bytes    = System.Text.Encoding.UTF8.GetBytes(json);
        var fileName = $"streamcircle-export-{user.Id}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json";
        return TypedResults.File(bytes, "application/json", fileName);
    }

    // ── DELETE /api/users/me ──────────────────────────────────────────────────
    // GDPR Art. 17 (right to erasure). Hard-deletes the user and every artefact
    // they own — events, files in R2, short URLs, refresh tokens, audit-log
    // entries via FK cascade. There is no undo; the caller (webapp) confirms
    // intent before invoking this.
    private static async Task<Results<NoContent, JsonHttpResult<ApiResponse<object?>>>> DeleteMe(
        AppDbContext db, ICurrentUserService currentUser, IFileStorageService storage,
        IEmailService emailService, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var userId = (await currentUser.ResolveAsync(ct)).Id.Value;

        // Capture user details before deletion for the confirmation email
        var user = await db.UserSet.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        // Gather event ids first so we know which R2 folders to wipe even if
        // the DB cascade goes wrong partway through.
        var eventIds = await db.EventSet.AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => e.Id)
            .ToListAsync(ct);

        // R2 cleanup is fire-and-forget against CancellationToken.None — we
        // don't want a client-aborted DELETE to leave R2 half-cleaned. Each
        // folder delete is independent; one failure shouldn't block others.
        foreach (var eventId in eventIds)
        {
            try
            {
                await storage.DeleteFolderAsync(eventId, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "DeleteMe: R2 folder cleanup failed for event {EventId} (continuing).", eventId);
            }
        }

        // Explicit ordered deletes so we don't have to rely on every FK being
        // configured for ON DELETE CASCADE. ExecuteDeleteAsync runs as a single
        // SQL DELETE per call — no entity materialisation.
        await db.RefreshTokenSet.Where(t => t.UserId == userId).ExecuteDeleteAsync(ct);
        await db.StreamCircleItemSet.Where(s => eventIds.Contains(s.EventId)).ExecuteDeleteAsync(ct);
        await db.ShortUrlSet.Where(s => eventIds.Contains(s.EventId)).ExecuteDeleteAsync(ct);
        await db.EventShareSet.Where(s => eventIds.Contains(s.EventId)).ExecuteDeleteAsync(ct);
        await db.EventPurchaseSet.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
        await db.UserStatsSet.Where(s => s.UserId == userId).ExecuteDeleteAsync(ct);
        await db.EventSet.Where(e => e.UserId == userId).ExecuteDeleteAsync(ct);
        await db.UserSet.Where(u => u.Id == userId).ExecuteDeleteAsync(ct);

        logger.LogInformation("DeleteMe: hard-deleted user {UserId} and {EventCount} owned event(s).",
            userId, eventIds.Count);

        if (user is not null)
            await emailService.SendAccountDeletedAsync(user.EmailAddress, user.FirstName, user.LangCode, ct);

        return TypedResults.NoContent();
    }

    // ── Helper ────────────────────────────────────────────────────────────────
    private static UserProfileResponse ToProfile(User u) => new(
        Id:           u.Id,
        EmailAddress: u.EmailAddress,
        FirstName:    u.FirstName,
        LastName:     u.LastName,
        LangCode:     u.LangCode,
        AvatarBase64: u.AvatarData is not null
            ? $"data:{u.AvatarContentType};base64,{Convert.ToBase64String(u.AvatarData)}"
            : null,
        HasPassword:  u.HasPassword,
        AuthProvider: u.AuthProvider,
        TimeZoneId: u.TimeZoneId);
}
