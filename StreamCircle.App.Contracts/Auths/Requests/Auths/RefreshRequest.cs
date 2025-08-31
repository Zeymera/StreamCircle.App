namespace StreamCircle.App.Contracts.Auths.Requests.Auths;

public sealed class RefreshRequest
{
    public required Guid UserId { get; set; }
    public required string RefreshToken { get; set; }
}

