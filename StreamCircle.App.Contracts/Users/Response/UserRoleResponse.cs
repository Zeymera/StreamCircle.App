namespace StreamCircle.App.Contracts.Users.Response;

public record UserRoleResponse
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}