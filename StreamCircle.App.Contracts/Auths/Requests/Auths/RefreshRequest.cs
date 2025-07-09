namespace StreamCircle.App.Contracts.Auths.Requests.Auths;

public sealed record RefreshRequest(Guid UserId, string RefreshToken);

