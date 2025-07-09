using StreamCircle.App.Domain.Models;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Domain.UserTokens;

namespace StreamCircle.App.Application.Abstractions;
public interface IUserService
{
    Task<User?> GetByKeyAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> GetUserByEmailAsync(string emailAddress, CancellationToken cancellationToken = default);
    Task<PaginatedResult<User>> GetPagedUsersAsync(int page = 1, int size = 25, CancellationToken cancellationToken = default);
    Task<UserToken?> GetUserTokenAsync(Guid userId, IReadOnlyCollection<byte> refreshToken);
    Task SaveUserTokenAsync(Guid userId, string accessToken, IReadOnlyCollection<byte> refreshToken, CancellationToken cancellationToken = default);
    Task<bool> SaveAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(User user, CancellationToken cancellationToken = default);
}
