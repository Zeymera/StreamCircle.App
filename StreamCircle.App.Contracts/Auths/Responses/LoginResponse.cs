namespace StreamCircle.App.Contracts.Auths.Responses;

public sealed record LoginResponse(
    string Token,
    string RefreshToken,
    string EmailAddress,
    string DisplayName,
    DateTime ExpiresAt,
    string? TimeZoneId = null,
    bool IsAdmin = false);


