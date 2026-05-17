using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Contracts.Users;
using StreamCircle.App.Contracts.Users.Requests;
using StreamCircle.App.Contracts.Users.Response;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.WebApi.Filters;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.EndPoints.Users;

internal static class UserEndpointBuilder
{
    private const long MaxAvatarBytes = 256 * 1024; // 256 KB

    public static void MapUserEndPoints(this IEndpointRouteBuilder app)
    {
        var users = app.MapGroup("/api/users");

        users.MapGet("/", GetAll)
            .WithName("GetUsers")
            .RequireAuthorization()
            .Produces<IReadOnlyList<UserResponse>>();

        users.MapPost("/register", Register)
            .WithName("RegisterUser")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationFilter<RegisterRequest>>()
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        users.MapGet("/me", GetMe)
            .WithName("GetCurrentUser")
            .RequireAuthorization()
            .Produces<UserProfileResponse>()
            .ProducesProblem(401);

        users.MapPut("/me", UpdateMe)
            .WithName("UpdateCurrentUser")
            .RequireAuthorization()
            .Produces<UserProfileResponse>()
            .ProducesProblem(401);

        users.MapPost("/me/avatar", UploadAvatar)
            .WithName("UploadAvatar")
            .RequireAuthorization()
            .DisableAntiforgery()
            .Produces<UserProfileResponse>()
            .ProducesProblem(400)
            .ProducesProblem(401);
    }

    // ── GET /api/users ────────────────────────────────────────────────────────
    private static async Task<Results<Ok<IReadOnlyList<UserResponse>>, NoContent>> GetAll(
        AppDbContext db, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var users  = await db.UserSet.AsNoTracking()
            .Select(u => new UserResponse(u.Id, u.EmailAddress, u.DisplayName))
            .ToListAsync(ct);

        logger.LogDebug("GetAll: returned {Count} users.", users.Count);
        return users.Count == 0
            ? TypedResults.NoContent()
            : TypedResults.Ok<IReadOnlyList<UserResponse>>(users);
    }

    // ── GET /api/users/me ─────────────────────────────────────────────────────
    private static async Task<Results<Ok<UserProfileResponse>, UnauthorizedHttpResult>> GetMe(
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("GetMe: unauthorized request.");
            return TypedResults.Unauthorized();
        }

        var user = await db.UserSet.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);

        if (user is null)
        {
            logger.LogWarning("GetMe: user {UserId} not found.", ctx.Id.Value);
            return TypedResults.Unauthorized();
        }

        logger.LogDebug("GetMe: profile retrieved for user {UserId}.", user.Id);
        return TypedResults.Ok(ToProfile(user));
    }

    // ── PUT /api/users/me ─────────────────────────────────────────────────────
    private static async Task<Results<Ok<UserProfileResponse>, UnauthorizedHttpResult>> UpdateMe(
        UserUpdateRequest request,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("UpdateMe: unauthorized request.");
            return TypedResults.Unauthorized();
        }

        var user = await db.UserSet.FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
        if (user is null)
        {
            logger.LogWarning("UpdateMe: user {UserId} not found.", ctx.Id.Value);
            return TypedResults.Unauthorized();
        }

        user.UpdateDetails(request.FirstName, request.LastName, request.PhoneNumber, request.LangCode);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Profile updated for user {UserId}.", user.Id);
        return TypedResults.Ok(ToProfile(user));
    }

    // ── POST /api/users/me/avatar ─────────────────────────────────────────────
    private static async Task<Results<Ok<UserProfileResponse>, BadRequest<string>, UnauthorizedHttpResult>> UploadAvatar(
        IFormFile file,
        AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger = loggerFactory.CreateLogger("Users");
        var ctx    = await currentUser.ResolveAsync(ct);
        if (!ctx.IsAuthenticated)
        {
            logger.LogWarning("UploadAvatar: unauthorized request.");
            return TypedResults.Unauthorized();
        }

        if (file.Length == 0)
        {
            logger.LogDebug("UploadAvatar: empty file rejected for user {UserId}.", ctx.Id.Value);
            return TypedResults.BadRequest("No file received.");
        }

        if (file.Length > MaxAvatarBytes)
        {
            logger.LogDebug("UploadAvatar: file too large ({Bytes} bytes) for user {UserId}.",
                file.Length, ctx.Id.Value);
            return TypedResults.BadRequest("Avatar must be under 256 KB.");
        }

        var mime = // ── POST /api/users/me/avatar ─────────────────────────────────────────────
private static async Task<Results<Ok<UserProfileResponse>, BadRequest<string>, UnauthorizedHttpResult>> UploadAvatar(
    IFormFile file,
    AppDbContext db, ICurrentUserService currentUser, ILoggerFactory loggerFactory, CancellationToken ct)
{
    var logger = loggerFactory.CreateLogger("Users");
    var ctx    = await currentUser.ResolveAsync(ct);
    if (!ctx.IsAuthenticated)
    {
        logger.LogWarning("UploadAvatar: unauthorized request.");
        return TypedResults.Unauthorized();
    }

    if (file.Length == 0)
    {
        logger.LogDebug("UploadAvatar: empty file rejected for user {UserId}.", ctx.Id.Value);
        return TypedResults.BadRequest("No file received.");
    }

    if (file.Length > MaxAvatarBytes)
    {
        logger.LogDebug("UploadAvatar: file too large ({Bytes} bytes) for user {UserId}.",
            file.Length, ctx.Id.Value);
        return TypedResults.BadRequest("Avatar must be under 256 KB.");
    }

    var mime = file.ContentType.ToUpperInvariant();
    if (!mime.StartsWith("IMAGE/", StringComparison.Ordinal))
    {
        logger.LogDebug("UploadAvatar: rejected non-image content type '{Mime}' for user {UserId}.",
            mime, ctx.Id.Value);
        return TypedResults.BadRequest("Only image files are allowed.");
    }

    var user = await db.UserSet.FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
    if (user is null)
    {
        logger.LogWarning("UploadAvatar: user {UserId} not found.", ctx.Id.Value);
        return TypedResults.Unauthorized();
    }

    using var ms = new MemoryStream();
    await file.CopyToAsync(ms, ct);
    user.SetAvatar(ms.ToArray(), mime);
    await db.SaveChangesAsync(ct);

    logger.LogInformation("Avatar uploaded for user {UserId}. ContentType={Mime} Size={Bytes}.",
        user.Id, mime, ms.Length);
    return TypedResults.Ok(ToProfile(user));
};
        if (!mime.StartsWith("image/", StringComparison.Ordinal))
        {
            logger.LogDebug("UploadAvatar: rejected non-image content type '{Mime}' for user {UserId}.",
                mime, ctx.Id.Value);
            return TypedResults.BadRequest("Only image files are allowed.");
        }

        var user = await db.UserSet.FirstOrDefaultAsync(u => u.Id == ctx.Id.Value, ct);
        if (user is null)
        {
            logger.LogWarning("UploadAvatar: user {UserId} not found.", ctx.Id.Value);
            return TypedResults.Unauthorized();
        }

        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        user.SetAvatar(ms.ToArray(), mime);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Avatar uploaded for user {UserId}. ContentType={Mime} Size={Bytes}.",
            user.Id, mime, ms.Length);
        return TypedResults.Ok(ToProfile(user));
    }

    // ── POST /api/users/register ──────────────────────────────────────────────
    private static async Task<Results<Created<UserResponse>, Conflict<string>>> Register(
        RegisterRequest request, AppDbContext db, ILoggerFactory loggerFactory, CancellationToken ct)
    {
        var logger      = loggerFactory.CreateLogger("Users");
        var emailExists = await db.UserSet.AnyAsync(u => u.EmailAddress == request.EmailAddress, ct);
        if (emailExists)
        {
            logger.LogWarning("Register: attempt with already-registered email.");
            return TypedResults.Conflict("An account with this email already exists.");
        }

        var user = User.Create(request.EmailAddress, request.FirstName, request.LastName,
            request.PhoneNumber, request.LangCode);
        user.SetPassword(PasswordHasher.Hash(request.Password));
        db.UserSet.Add(user);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("User {UserId} registered successfully.", user.Id);
        return TypedResults.Created($"/api/users/{user.Id}",
            new UserResponse(user.Id, user.EmailAddress, user.DisplayName));
    }

    // ── Helper ────────────────────────────────────────────────────────────────
    private static UserProfileResponse ToProfile(User u) => new(
        Id:           u.Id,
        EmailAddress: u.EmailAddress,
        FirstName:    u.FirstName,
        LastName:     u.LastName,
        PhoneNumber:  u.PhoneNumber,
        LangCode:     u.LangCode,
        AvatarBase64: u.AvatarData is not null
            ? $"data:{u.AvatarContentType};base64,{Convert.ToBase64String(u.AvatarData)}"
            : null);
}
