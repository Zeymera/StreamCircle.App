namespace StreamCircle.App.Contracts.Users.Requests;

public sealed class ResetPasswordRequest
{
    public required string EmailAddress { get; set; }

}
