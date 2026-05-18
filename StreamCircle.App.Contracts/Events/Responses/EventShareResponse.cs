namespace StreamCircle.App.Contracts.Events.Responses;

public sealed record EventShareResponse(
    Guid     ShareId,
    string   Token,
    Uri GalleryUrl,
    bool     IsActive,
    DateTime CreatedAt,
    DateTime ExpiresAt);
