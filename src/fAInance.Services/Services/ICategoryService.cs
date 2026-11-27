using fAInance.Services.Entities;
using fAInance.Services.Models;

namespace fAInance.Services.Services;

public interface ICategoryService
{
    /// <summary>All categories ordered by type then name, optionally only those of one type.</summary>
    Task<IReadOnlyList<Category>> GetAllAsync(TransactionType? type = null, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.NotFoundException"/>
    Task<Category> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.ValidationException"/>
    Task<Category> CreateAsync(CategoryInput input, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.NotFoundException"/>
    /// <exception cref="Exceptions.ValidationException"/>
    Task<Category> UpdateAsync(string id, CategoryInput input, CancellationToken cancellationToken = default);

    /// <summary>Deletes a category. Fails when any transaction still uses it.</summary>
    /// <exception cref="Exceptions.NotFoundException"/>
    /// <exception cref="Exceptions.ValidationException"/>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Number of transactions per category id.</summary>
    Task<IReadOnlyDictionary<string, int>> GetUsageCountsAsync(CancellationToken cancellationToken = default);

    /// <summary>Seeds a starter set of categories if none exist.</summary>
    Task EnsureDefaultsAsync(CancellationToken cancellationToken = default);
}
