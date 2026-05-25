namespace StreamCircle.App.Contracts.Contacts;

public sealed record ContactFormRequest(
    string FirstName,
    string LastName,
    string Email,
    string Topic,
    string Message);
