namespace StreamCircle.App.Domain.Users;

public sealed record CurrentUser(UserId Id)
{
    public static readonly CurrentUser Anonymous = new(UserId.Empty);
    public bool IsAuthenticated => !Id.IsEmpty;
}
