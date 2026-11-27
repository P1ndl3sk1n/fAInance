using fAInance.Services.Entities;

namespace fAInance.Services.Models;

/// <summary>A transaction enriched with its category's display data.</summary>
public record TransactionView(
    string Id,
    decimal Amount,
    TransactionType Type,
    string CategoryId,
    string CategoryName,
    string? CategoryColor,
    string? Description,
    DateTime Date)
{
    /// <summary>Amount with sign: positive for income, negative for expenses.</summary>
    public decimal SignedAmount => Type == TransactionType.Income ? Amount : -Amount;
}
