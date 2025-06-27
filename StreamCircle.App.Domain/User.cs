using StreamCircle.App.Domain.Abstractions;

namespace StreamCircle.App.Domain;

public sealed class User : IEntity<int>, IAuditEntity
{
    public int Id { get; private set; }
    public string EmailAddress { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }

    public DateTime CreatedAt { get; set; }
    public int CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? UpdatedBy { get; set; }

    private User(string emailAddress, string firstName, string lastName, string? phoneNumber)
    {
        EmailAddress = emailAddress;
        FirstName = firstName;
        LastName = lastName;
        PhoneNumber = phoneNumber;
    }

    public static User Create(string emailAddress, string firstName, string lastName, string? phoneNumber = null) =>
        new(
            emailAddress: emailAddress,
            firstName: firstName,
            lastName: lastName,
            phoneNumber: phoneNumber
        );
}
