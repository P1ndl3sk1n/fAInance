using fAInance.Services.Models;

namespace fAInance.Services.Services;

public interface ITransactionService
{
    /// <summary>Transactions matching the filter, newest first, with category display data.</summary>
    Task<IReadOnlyList<TransactionView>> GetAsync(TransactionFilter filter, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.NotFoundException"/>
    Task<TransactionView> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.ValidationException"/>
    Task<TransactionView> CreateAsync(TransactionInput input, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.NotFoundException"/>
    /// <exception cref="Exceptions.ValidationException"/>
    Task<TransactionView> UpdateAsync(string id, TransactionInput input, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.NotFoundException"/>
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Income, expenses, balance and per-category totals for one calendar month.</summary>
    Task<MonthlySummary> GetMonthlySummaryAsync(int year, int month, CancellationToken cancellationToken = default);
}
