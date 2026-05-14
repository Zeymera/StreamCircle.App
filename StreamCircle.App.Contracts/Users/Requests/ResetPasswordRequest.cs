namespace StreamCircle.App.Contracts.Users.Requests;

public sealed record ResetPasswordRequest(string Token, string NewPassword);
