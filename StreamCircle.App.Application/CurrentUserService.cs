using StreamCircle.App.Application.Abstractions;

namespace StreamCircle.App.Application;

public sealed class CurrentUserService : ICurrentUserService
{
    public Guid UserId => Guid.CreateVersion7();
    public string EmailAddress => "admin@streamcircle.com";
}