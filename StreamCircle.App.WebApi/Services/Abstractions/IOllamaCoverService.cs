using StreamCircle.App.Domain.Events;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IOllamaCoverService
{
    Task<byte[]> GenerateAsync(Event ev, CancellationToken ct = default);
}
