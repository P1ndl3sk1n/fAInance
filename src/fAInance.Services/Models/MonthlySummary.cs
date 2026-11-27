namespace fAInance.Services.Models;

/// <summary>Totals for one calendar month.</summary>
public record MonthlySummary(
    int Year,
    int Month,
    decimal TotalIncome,
    decimal TotalExpenses,
    int TransactionCount,
    IReadOnlyList<CategoryTotal> ExpensesByCategory,
    IReadOnlyList<CategoryTotal> IncomeByCategory)
{
    public decimal Balance => TotalIncome - TotalExpenses;
}

/// <summary>Sum of transactions for a single category, with its share of the type's total (0..1).</summary>
public record CategoryTotal(string CategoryId, string CategoryName, string? CategoryColor, decimal Total, decimal Share);
