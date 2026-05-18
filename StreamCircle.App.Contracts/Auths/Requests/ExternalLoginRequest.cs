namespace StreamCircle.App.Contracts.Auths.Requests;

public sealed record ExternalLoginRequest(
    string  Provider,
    string  Email,
    string? DisplayName,
    Uri? AvatarUrl = null);
