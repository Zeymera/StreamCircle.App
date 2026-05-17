namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventShareResponse(
    Guid     ShareId,
    /// <summary>Raw (unhashed) token — presented to the user in the gallery URL.</summary>
    string   Token,
    string   GalleryUrl,
    bool     IsActive,
    DateTime CreatedAt,
    DateTime ExpiresAt);
