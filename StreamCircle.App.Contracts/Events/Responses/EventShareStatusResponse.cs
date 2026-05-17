namespace StreamCircle.App.Contracts.Events.Responses;

/// <summary>
/// Share status without the raw token — used to check whether an active share exists.
/// The raw token is only returned once (at creation) and is never stored in plaintext.
/// </summary>
public sealed record EventShareStatusResponse(
    Guid?    ShareId,
    bool     HasActiveShare,
    DateTime? ExpiresAt,
    DateTime? CreatedAt);
