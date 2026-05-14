namespace StreamCircle.App.Contracts.Users.Response;

public sealed record UserProfileResponse(
    int     Id,
    string  EmailAddress,
    string  FirstName,
    string  LastName,
    string? PhoneNumber,
    string  LangCode,
    string? AvatarBase64);
