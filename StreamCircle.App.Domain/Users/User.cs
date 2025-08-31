using StreamCircle.App.Domain.Attributes;
using System.Security.Cryptography;

namespace StreamCircle.App.Domain.Users;

[AuditEntityName(nameof(UserAudit))]
public sealed class User(
    string emailAddress,
    string firstName,
    string lastName,
    string langCode = "en-Us",
    string? phoneNumber = null)
    : BaseEntity<Guid>
{
    public override Guid Key { get; set; } = Guid.CreateVersion7();
    public string EmailAddress { get; private set; } = emailAddress;
    public string FirstName { get; private set; } = firstName;
    public string LastName { get; private set; } = lastName;
    public string LangCode { get; private set; } = langCode;
    public string? PhoneNumber { get; private set; } = phoneNumber;
    public bool EmailConfirmed { get; private set; }
    public DateTimeOffset? LockoutEnd { get; private set; }
    public bool LockoutEnabled { get; private set; }
    public int? AccessFailedCount { get; private set; }
    public IReadOnlyList<byte> PasswordHash { get; private set; } = [];
    public IReadOnlyList<byte> PasswordSalt { get; private set; } = [];
    public ICollection<UserCompany> UserCompanies { get; private set; } = [];
    public void EmailConfirmedSet() => EmailConfirmed = true;
    public void SetPassword(string plainTextPassword)
    {
        PasswordSalt = RandomNumberGenerator.GetBytes(16); // Generate a 16-byte salt
        PasswordHash = Rfc2898DeriveBytes.Pbkdf2(
            plainTextPassword.ToArray(),
            PasswordSalt.ToArray(),
            100_000,
            HashAlgorithmName.SHA512,
            64
        );
    }
    public bool VerifyPassword(string passwordToCheck)
    {
        var computedHash = Rfc2898DeriveBytes.Pbkdf2(
            passwordToCheck,
            PasswordSalt.ToArray(),
            100_000,
            HashAlgorithmName.SHA512,
            64
        );
        return CryptographicOperations.FixedTimeEquals(PasswordHash.ToArray(), computedHash);
    }
    public void UpdateUser(string? firstName, string? lastName, string? langCode, string? phoneNumber = null)
    {
        FirstName = firstName ?? FirstName;
        LastName = lastName ?? LastName;
        LangCode = langCode ?? LangCode;
        PhoneNumber = phoneNumber ?? PhoneNumber;
    }
}
