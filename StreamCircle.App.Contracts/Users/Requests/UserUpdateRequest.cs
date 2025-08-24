namespace StreamCircle.App.Contracts.Users.Requests;
public sealed record UserUpdateRequest(string FirstName,
    string LastName,
    string LangCode,
    string? PhoneNumber = null);