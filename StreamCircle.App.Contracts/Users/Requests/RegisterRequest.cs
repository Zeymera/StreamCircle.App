namespace StreamCircle.App.Contracts.Users.Requests;
public sealed class RegisterRequest
{
    public required string EmailAddress { get; set; }
    public required string Password { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? PhoneNumber { get; set; }
    public string LangCode { get; set; } = "en-Us";
}
