namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IUrlShorterService
{
    public Task<Uri> ShortenUrlAsync(int userId, Guid eventId);
}
