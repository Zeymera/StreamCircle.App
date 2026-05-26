using StreamCircle.App.Domain.Common;

namespace StreamCircle.App.Domain.Users;

public sealed class User : Entity<int>
{
    public string  EmailAddress  { get; private set; } = string.Empty;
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
    /// <summary>UTC timestamp the user accepted the Terms of Service. Null = legacy user / not yet accepted.</summary>
    public DateTime? TermsAcceptedAt { get; private set; }

    private readonly List<RefreshToken> _refreshTokens = [];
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

    public static User Create(string emailAddress, string firstName, string lastName,
        string langCode = "en", string authProvider = "Local")
    {
        ArgumentNullException.ThrowIfNull(emailAddress);
        ArgumentNullException.ThrowIfNull(langCode);
        ArgumentNullException.ThrowIfNull(authProvider);
        ArgumentNullException.ThrowIfNull(firstName);
        ArgumentNullException.ThrowIfNull(lastName);
        return new()
        {
            EmailAddress    = emailAddress,
            FirstName       = firstName.Trim(),
            LastName        = lastName.Trim(),
            LangCode        = langCode.Trim().ToLowerInvariant(),
            AuthProvider    = authProvider,
            TermsAcceptedAt = DateTime.UtcNow,
        };
    }
}
