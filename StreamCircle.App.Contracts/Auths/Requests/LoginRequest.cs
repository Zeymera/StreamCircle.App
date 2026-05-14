namespace StreamCircle.App.Contracts.Auths.Requests;

public sealed record LoginRequest(string EmailAddress, string Password);
