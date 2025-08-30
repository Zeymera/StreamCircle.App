namespace StreamCircle.App.Contracts.Auths.Requests.Auths;
public sealed class LoginRequest
{
    public string EmailAddress { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
