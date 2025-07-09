using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.Application.Abstractions;
public interface IJwtTokenService
{
    public string CreateToken(User user);
    public byte[] GetRefreshToken();
}