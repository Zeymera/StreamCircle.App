using Microsoft.EntityFrameworkCore;
using StreamCircle.App.Domain.Models;
using System.Linq.Expressions;

namespace StreamCircle.App.Domain.Abstractions;
public interface IRepository<TEntity, TKey> where TEntity : class, IEntity<TKey>
{
    Task<TEntity?> GetByKeyAsync(TKey id, CancellationToken cancellationToken = default);
    Task<IEnumerable<TEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<TEntity>> FindAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken cancellationToken = default);
    Task<PaginatedResult<TEntity>> GetPagedAsync<TOrderKey>(int? page = 1, int? pageSize = 25,
        Expression<Func<TEntity, bool>>? filter = null,
        Expression<Func<TEntity, TOrderKey>>? orderBy = null,
        bool ascending = true,
        CancellationToken cancellationToken = default);

    void Add(TEntity entity);
    void Update(TEntity entity);
    void Delete(TEntity entity);
    void Attach(TEntity entity);
    Task ExecuteSqlRawAsync(string sql, CancellationToken cancellationToken = default);
    Task<int> PersistToDbAsync(CancellationToken cancellationToken = default);
    DbContext DbContext { get; }
}