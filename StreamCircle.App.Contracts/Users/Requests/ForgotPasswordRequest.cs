namespace StreamCircle.App.Contracts.Users.Requests;

public sealed class ForgotPasswordRequest
{
    public required string EmailAddress { get; set; }
}
