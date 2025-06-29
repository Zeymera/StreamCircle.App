using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Attributes;

namespace StreamCircle.App.Domain;

[AuditEntityName("UserAudit")]
public sealed class User(string emailAddress, string firstName, string lastName, string? phoneNumber = null) : EntityBase<int>, IAuditEntity
{
    public override int Key { get; set; }
    public string EmailAddress { get; private set; } = emailAddress;
    public string FirstName { get; private set; } = firstName;
    public string LastName { get; private set; } = lastName;
    public string? PhoneNumber { get; private set; } = phoneNumber;
}
