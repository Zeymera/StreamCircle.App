namespace StreamCircle.App.Contracts.Files;

public sealed record FeedItem(Guid FileId, DateTime CreatedAt)
{
    public Uri ThumbnailUrl => new($"/api/files/{FileId}/thumbnail", UriKind.Relative);
    public Uri FileUrl      => new($"/api/files/{FileId}",           UriKind.Relative);
}
