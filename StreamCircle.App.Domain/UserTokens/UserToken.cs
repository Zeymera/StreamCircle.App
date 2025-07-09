using StreamCircle.App.Domain.Abstractions;

namespace StreamCircle.App.Domain.UserTokens;
public sealed class UserToken(Guid userId,
    string token,
    IReadOnlyCollection<byte> refreshToken)
    : IEntity<Guid>
{
    public Guid Key { get; set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; } = userId;
    public string Token { get; private set; } = token;
    public IReadOnlyCollection<byte> RefreshToken { get; private set; } = refreshToken;
}
