namespace StreamCircle.App.Contracts.Users.Requests;
public sealed record RegisterRequest(string EmailAddress, string Password,
    string FirstName,
    string LastName,
    string? PhoneNumber = null,
    string LangCode = "en-Us");
