namespace StreamCircle.App.Application.Abstractions;

public interface IUrlShorterService
{
    public Uri ShortenUrl(Guid eventId);
}