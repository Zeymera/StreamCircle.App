using StreamCircle.App.Domain.Users;

namespace StreamCircle.App.WebApi.Services.Abstractions;

internal interface IUserService
{
    Task<User?> GetByKeyAsync(int id, CancellationToken cancellationToken = default);
    Task<User?> GetUserByEmailAsync(string emailAddress, CancellationToken cancellationToken = default);
    Task<bool> SaveAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> UpdateAsync(User user, CancellationToken cancellationToken = default);
}
