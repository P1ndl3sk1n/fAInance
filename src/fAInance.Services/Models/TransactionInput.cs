using System.ComponentModel.DataAnnotations;
using fAInance.Services.Entities;

namespace fAInance.Services.Models;

/// <summary>Data needed to create or update a transaction.</summary>
public class TransactionInput
{
    public const int DescriptionMaxLength = 200;

    // Limits are parsed with the invariant culture so "0.01" works on machines whose decimal separator is a comma.
    [Range(typeof(decimal), "0.01", "1000000000",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true,
        ErrorMessage = "Amount must be between 0.01 and 1,000,000,000.")]
    public decimal Amount { get; set; }

    public TransactionType Type { get; set; } = TransactionType.Expense;

    [Required(ErrorMessage = "Please choose a category.")]
    public string CategoryId { get; set; } = string.Empty;

    [StringLength(DescriptionMaxLength, ErrorMessage = "Description must be at most 200 characters.")]
    public string? Description { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;
}
