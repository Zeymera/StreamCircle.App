using StreamCircle.App.Application.Abstractions;

namespace StreamCircle.App.Application;

public class CurrentUserService : ICurrentUserService
{
    public int UserId { get { return 1; } }
    public string EmailAddress { get { return "admin@streamcircle.com"; } }
}