namespace StreamCircle.App.Contracts.Users.Requests;

public sealed record ResetPasswordRequest(string Email, string ResetCode, string NewPassword);
