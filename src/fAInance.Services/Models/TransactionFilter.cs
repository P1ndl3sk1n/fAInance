using fAInance.Services.Entities;

namespace fAInance.Services.Models;

/// <summary>Filter for listing transactions. Year + Month select a calendar month; null means "all".</summary>
public class TransactionFilter
{
    public int? Year { get; set; }
    public int? Month { get; set; }
    public TransactionType? Type { get; set; }
    public string? CategoryId { get; set; }

    /// <summary>Optional cap on the number of results (newest first).</summary>
    public int? Limit { get; set; }
}
