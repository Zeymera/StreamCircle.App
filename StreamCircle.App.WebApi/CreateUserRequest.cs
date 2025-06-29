namespace StreamCircle.App.WebApi;

#pragma warning disable CA1515 // Consider making public types internal
public sealed record CreateUserRequest(string Email, string FirstName, string LastName);
#pragma warning restore CA1515 // Consider making public types internal