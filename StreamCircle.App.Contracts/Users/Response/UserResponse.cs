namespace StreamCircle.App.Contracts.Users;
public record UserResponse(Guid Id, string EmailAddress, string FirstName, string LastName,
    string? PhoneNumber, string? LangCode, bool EmailConfirmed
    , DateTimeOffset? LockoutEnd, bool LockoutEnabled, int? AccessFailedCount);
