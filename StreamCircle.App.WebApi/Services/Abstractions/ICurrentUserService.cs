using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface ICurrentUserService
{
    bool IsAuthenticated { get; }
    Task<CurrentUser> ResolveAsync(CancellationToken ct = default);
}
