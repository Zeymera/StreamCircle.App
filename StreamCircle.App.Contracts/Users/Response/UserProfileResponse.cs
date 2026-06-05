namespace StreamCircle.App.Contracts.Users.Response;

public sealed record UserProfileResponse(
    int     Id,
    string  EmailAddress,
    string  FirstName,
    string  LastName,
    string  LangCode,
    string? AvatarBase64,
    bool    HasPassword,
    string  AuthProvider,
    string? TimeZoneId);
