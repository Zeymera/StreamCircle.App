namespace StreamCircle.App.Contracts.Auths.Responses.Auths;
public sealed record class LoginResult(
    string FirstName,
    string LastName,
    string Language,
    string AccessToken,
    string RefreshToken);

