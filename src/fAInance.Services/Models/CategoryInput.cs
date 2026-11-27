using System.ComponentModel.DataAnnotations;
using fAInance.Services.Entities;

namespace fAInance.Services.Models;

/// <summary>Data needed to create or update a category.</summary>
public class CategoryInput
{
    public const int NameMaxLength = 50;

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(NameMaxLength, ErrorMessage = "Category name must be at most 50 characters.")]
    public string Name { get; set; } = string.Empty;

    public TransactionType Type { get; set; } = TransactionType.Expense;

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Colour must be a hex value like #4caf50.")]
    public string? Color { get; set; }
}
