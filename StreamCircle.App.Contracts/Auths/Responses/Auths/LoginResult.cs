namespace StreamCircle.App.Contracts.Auths.Responses.Auths;
public sealed record class LoginResult(
    string AccessToken,
    string RefreshToken);

