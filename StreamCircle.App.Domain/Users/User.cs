using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class User : AuditableEntity<int>
{
    public string EmailAddress { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string DisplayName => $"{FirstName} {LastName}";
    public string PasswordHash { get; private set; } = string.Empty;
    public bool HasPassword => !string.IsNullOrEmpty(PasswordHash);
    public DateTime? LastLoginAt { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string LangCode { get; private set; } = "en";
#pragma warning disable CA1819  // EF Core needs a direct byte[] for bytea columns
    public byte[]? AvatarData { get; private set; }
#pragma warning restore CA1819
    public string? AvatarContentType { get; private set; }

    private readonly List<RefreshToken> _refreshTokens = [];
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    public void RecordLogin() => LastLoginAt = DateTime.UtcNow;
    public void UpdatePassword(string newPasswordHash) => PasswordHash = newPasswordHash;
    public void SetPassword(string passwordHash) => PasswordHash = passwordHash;

    public void UpdateDetails(string? firstName, string? lastName, string? phoneNumber, string? langCode)
    {
        if (!string.IsNullOrWhiteSpace(firstName))  FirstName   = firstName.Trim();
        if (!string.IsNullOrWhiteSpace(lastName))   LastName    = lastName.Trim();
        if (phoneNumber is not null)                PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
#pragma warning disable CA1308  // language codes are conventionally lowercase (en, tr, nl)
        if (!string.IsNullOrWhiteSpace(langCode))   LangCode    = langCode.Trim().ToLowerInvariant();
#pragma warning restore CA1308
    }

    public void SetAvatar(byte[] data, string contentType)
    {
        AvatarData        = data;
        AvatarContentType = contentType;
    }

    public void RemoveAvatar()
    {
        AvatarData        = null;
        AvatarContentType = null;
    }

    public static User Create(string emailAddress, string firstName, string lastName,
        string? phoneNumber = null, string langCode = "en") => new()
    {
        EmailAddress = emailAddress,
        FirstName    = firstName.Trim(),
        LastName     = lastName.Trim(),
        PhoneNumber  = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
#pragma warning disable CA1308
        LangCode     = langCode.Trim().ToLowerInvariant(),
#pragma warning restore CA1308
    };
}
