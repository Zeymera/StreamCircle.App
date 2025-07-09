namespace StreamCircle.App.Contracts.Auths.Responses.Auths;

public sealed record class RefreshResult(string AccessToken,
    string RefreshToken);

