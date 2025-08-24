namespace StreamCircle.App.Application.Abstractions;

public interface IUrlShorterService
{
    public Task<Uri> ShortenUrlAsync(Guid Id);
}