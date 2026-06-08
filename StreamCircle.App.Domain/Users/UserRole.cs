namespace StreamCircle.App.Domain.Users;

public sealed class UserRole
{
    public int UserId { get; private set; }
    public int RoleId { get; private set; }

    public User User { get; private set; } = default!;
    public Role Role { get; private set; } = default!;

    private UserRole() { }

    public static UserRole Create(int userId, int roleId) =>
        new() { UserId = userId, RoleId = roleId };
}
