namespace StreamCircle.App.Contracts.Users.Requests;
public sealed class RegisterRequest
{
    public string EmailAddress { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string LangCode { get; set; } = "en-Us";
}
