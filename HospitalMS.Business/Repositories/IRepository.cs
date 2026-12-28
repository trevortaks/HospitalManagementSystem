using HospitalMS.Business.Models;

namespace HospitalMS.Business.Repositories;

public interface IRepository<TEntity>
    where TEntity : class
{
    Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    /// <summary>Read-only list of the entities <paramref name="query"/> selects, filtered and limited by the database.</summary>
    Task<IReadOnlyList<TEntity>> ListAsync(Func<IQueryable<TEntity>, IQueryable<TEntity>> query, CancellationToken cancellationToken = default);
    /// <summary>One page of what <paramref name="query"/> selects, in its order.</summary>
    Task<PagedResult<TEntity>> PageAsync(
        Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>> query, int page, int pageSize, CancellationToken cancellationToken = default);
    Task AddAsync(TEntity entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(TEntity entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(TEntity entity, CancellationToken cancellationToken = default);
}
