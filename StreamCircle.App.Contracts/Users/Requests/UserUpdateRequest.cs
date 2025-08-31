namespace StreamCircle.App.Contracts.Users.Requests;
public sealed class UserUpdateRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? LangCode { get; set; }
    public string? PhoneNumber { get; set; }
}