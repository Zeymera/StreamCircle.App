using StreamCircle.App.Application.Abstractions;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Models;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Domain.UserTokens;

namespace StreamCircle.App.Application;

public sealed class EventService(IRepository<UserToken, Guid> userTokenRepository,
    IRepository<User, Guid> userRepository) : IUserService
{
    public async Task<User?> GetByKeyAsync(Guid id, CancellationToken cancellationToken = default) => await userRepository.GetByKeyAsync(id, cancellationToken);
    public async Task<User?> GetUserByEmailAsync(string emailAddress, CancellationToken cancellationToken = default)
        => (await userRepository.FindAsync(u => u.EmailAddress == emailAddress, cancellationToken)).FirstOrDefault();
    public async Task<PaginatedResult<User>> GetPagedUsersAsync(int page = 1, int size = 25, CancellationToken cancellationToken = default)
        => await userRepository.GetPagedAsync(
        page: 1,
        pageSize: 25,
        filter: null,
        orderBy: u => u.Key,
        ascending: true,
        cancellationToken);

    public async Task SaveUserTokenAsync(Guid userId, string accessToken, IReadOnlyCollection<byte> refreshToken, CancellationToken cancellationToken = default)
    {
        userTokenRepository.Add(new UserToken(userId, accessToken, [.. refreshToken]));
        await userTokenRepository.PersistToDbAsync(cancellationToken);
    }

    public async Task<UserToken?> GetUserTokenAsync(Guid userId, IReadOnlyCollection<byte> refreshToken) => (await userTokenRepository.FindAsync(p => p.UserId == userId && p.RefreshToken == refreshToken)).FirstOrDefault();
    public async Task<bool> SaveAsync(User user, CancellationToken cancellationToken = default)
    {
        userRepository.Add(user);
        var inserted = await userRepository.PersistToDbAsync(cancellationToken);
        return inserted>0;
    }

    public async Task<bool> DeleteAsync(User user, CancellationToken cancellationToken = default)
    {
        userRepository.Delete(user);
        var deleted = await userRepository.PersistToDbAsync(cancellationToken);
        return deleted>0;
    }

    public async Task<bool> UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        userRepository.Update(user);
        var updated = await userRepository.PersistToDbAsync(cancellationToken);
        return updated > 0;
    }
}