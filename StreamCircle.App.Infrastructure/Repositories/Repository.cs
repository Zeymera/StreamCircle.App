using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Abstractions;
using StreamCircle.App.Domain.Models;
using System.Linq.Expressions;

namespace StreamCircle.App.Infrastructure.Repositories;
public class Repository<T, TKey>(AppDbContext DBContext) : IRepository<T, TKey>
    where T : class, IEntity<TKey>
{
    private readonly DbSet<T> _dbSet = DBContext.Set<T>();

    public DbContext DbContext => DBContext;

    public async Task<T?> GetByKeyAsync(TKey id, CancellationToken cancellationToken = default) => await _dbSet.FindAsync([id], cancellationToken: cancellationToken);

    public async Task<IEnumerable<T>> GetAllAsync(CancellationToken cancellationToken = default) => await _dbSet.ToListAsync(cancellationToken);

    public async Task<IEnumerable<T>> FindAsync(Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) => await _dbSet.Where(predicate).ToListAsync(cancellationToken);

    public async Task<PaginatedResult<T>> GetPagedAsync<TOrderKey>(int? page = 1, int? pageSize = 25,
        Expression<Func<T, bool>>? filter = null,
        Expression<Func<T, TOrderKey>>? orderBy = null,
        bool ascending = true,
        CancellationToken cancellationToken = default)
    {
        page ??= 1;
        pageSize ??= 25;

        var query = _dbSet.AsQueryable();

        if (filter != null)
            query = query.Where(filter);

        if (orderBy != null)
            query = ascending ? query.OrderBy(orderBy) : query.OrderByDescending(orderBy);
        else
            query = ascending ? query.OrderBy(e => e.Key) : query.OrderByDescending(e => e.Key);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page.Value - 1) * pageSize.Value).Take(pageSize.Value).ToListAsync(cancellationToken);

        return new PaginatedResult<T>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page.Value,
            PageSize = pageSize.Value
        };
    }

    public void Add(T entity) => _dbSet.Add(entity);

    public void Update(T entity) => _dbSet.Update(entity);

    public void Delete(T entity) => _dbSet.Remove(entity);

    public void Attach(T entity) => DBContext.Attach(entity);

    public Task ExecuteSqlRawAsync(string sql, CancellationToken cancellationToken = default) => DBContext.Database.ExecuteSqlRawAsync(sql, cancellationToken);

    public Task<int> PersistToDbAsync(CancellationToken cancellationToken = default) => DBContext.SaveChangesAsync(cancellationToken);
}
