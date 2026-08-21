using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class User : Entity<int>
{
    public string  EmailAddress  { get; private set; } = string.Empty;
    public string EmailHash { get; private set; } = string.Empty;
    public short EmailHashVersion { get; private set; }
    public string  FirstName     { get; private set; } = string.Empty;
    public string  LastName      { get; private set; } = string.Empty;
    public string  DisplayName   => $"{FirstName} {LastName}".Trim();
    public string  PasswordHash  { get; private set; } = string.Empty;
    public bool    HasPassword   => !string.IsNullOrEmpty(PasswordHash);
    public string  AuthProvider  { get; private set; } = "Local";
    public DateTime? LastLoginAt { get; private set; }
    public string LangCode { get; private set; } = "en";
    public byte[]? AvatarData { get; private set; }
    public string? AvatarContentType { get; private set; }
    public DateTime? TermsAcceptedAt { get; private set; }

    public string? TimeZoneId { get; private set; }

    public DateTime? EmailVerifiedAt { get; private set; }
    public bool IsEmailVerified => EmailVerifiedAt is not null;

    private readonly List<RefreshToken> _refreshTokens = [];
    private readonly List<UserRole>     _userRoles     = [];
    public IReadOnlyCollection<UserRole> UserRoles => _userRoles.AsReadOnly();
    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now.UtcDateTime;
    public void UpdatePassword(string newPasswordHash) => PasswordHash = newPasswordHash;
    public void SetPassword(string passwordHash) => PasswordHash = passwordHash;

    public void UpdateDetails(string? firstName, string? lastName, string? langCode)
    {
        if (!string.IsNullOrWhiteSpace(firstName))  FirstName   = firstName.Trim();
        if (!string.IsNullOrWhiteSpace(lastName))   LastName    = lastName.Trim();
        if (!string.IsNullOrWhiteSpace(langCode))   LangCode    = langCode.Trim().ToLowerInvariant();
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

    public void SetTimeZone(string timeZoneId) => TimeZoneId = timeZoneId;

    public void VerifyEmail(DateTimeOffset now) => EmailVerifiedAt = now.UtcDateTime;

    public static User Create(string emailAddress, string emailHash, string firstName, string lastName,
        string authProvider = "Local", string? langCode = "en", string? timeZoneId = null)
    {
        ArgumentNullException.ThrowIfNull(emailAddress);
        ArgumentException.ThrowIfNullOrEmpty(emailHash);
        ArgumentNullException.ThrowIfNull(langCode);
        ArgumentNullException.ThrowIfNull(authProvider);
        ArgumentNullException.ThrowIfNull(firstName);
        ArgumentNullException.ThrowIfNull(lastName);
        return new()
        {
            EmailAddress    = emailAddress,
            EmailHash       = emailHash,
            FirstName       = firstName.Trim(),
            LastName        = lastName.Trim(),
            LangCode        = langCode.Trim().ToLowerInvariant(),
            AuthProvider    = authProvider,
            TermsAcceptedAt = DateTime.UtcNow,
            TimeZoneId      = timeZoneId
        };
    }
}
