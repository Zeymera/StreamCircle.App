namespace StreamCircle.App.Domain.Users;

public sealed class Role
{
    public int    Id   { get; private set; }
    public string Name { get; private set; } = default!;

    private Role() { }

    public static Role Create(string name) => new() { Name = name };

    public const string Admin = "Admin";
}
