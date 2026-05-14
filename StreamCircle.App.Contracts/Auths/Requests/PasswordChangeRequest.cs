namespace StreamCircle.App.Contracts.Auths.Requests;

public sealed record PasswordChangeRequest(string CurrentPassword, string NewPassword);