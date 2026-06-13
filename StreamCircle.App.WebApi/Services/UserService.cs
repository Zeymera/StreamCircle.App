using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Users;
using StreamCircle.App.Infrastructure;
using StreamCircle.App.Infrastructure.Abstractions;
using StreamCircle.App.WebApi.Services.Abstractions;

namespace StreamCircle.App.WebApi.Services;

internal sealed class UserService(AppDbContext dbContext, IEmailCryptoService cryptoService) : IUserService
{
    public async Task<User?> GetByKeyAsync(int id, CancellationToken cancellationToken = default) => await dbContext.FindAsync<User>(id, cancellationToken);
    public async Task<User?> GetUserByEmailAsync(string emailAddress, CancellationToken cancellationToken = default)
        => await dbContext.Set<User>().FirstOrDefaultAsync(u => u.EmailHash == cryptoService.Hash(emailAddress), cancellationToken);
    public async Task<bool> SaveAsync(User user, CancellationToken cancellationToken = default)
    {        
        dbContext.Add(user);
        var inserted = await dbContext.SaveChangesAsync(cancellationToken);
        return inserted>0;
    }

    public async Task<bool> DeleteAsync(User user, CancellationToken cancellationToken = default)
    {
        dbContext.Remove(user);
        var deleted = await dbContext.SaveChangesAsync(cancellationToken);
        return deleted>0;
    }

    public async Task<bool> UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        dbContext.Update(user);
        var updated = await dbContext.SaveChangesAsync(cancellationToken);
        return updated > 0;
    }
}
