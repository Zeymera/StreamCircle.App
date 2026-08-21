namespace StreamCircle.App.Contracts.Users.Requests;

public sealed record VerifyEmailCodeRequest(string EmailAddress, string Code);
