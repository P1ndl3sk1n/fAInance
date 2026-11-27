using System.ComponentModel.DataAnnotations;

namespace fAInance.Services.Options;

/// <summary>
/// MongoDB connection settings, bound from the "MongoDb" configuration section.
/// </summary>
public class MongoDbOptions
{
    public const string SectionName = "MongoDb";

    [Required]
    public string ConnectionString { get; set; } = "mongodb://localhost:27017";

    [Required]
    public string DatabaseName { get; set; } = "fAInance";

    [Required]
    public string CategoriesCollection { get; set; } = "categories";

    [Required]
    public string TransactionsCollection { get; set; } = "transactions";

    /// <summary>How long to wait for a reachable MongoDB server before an operation fails.</summary>
    [Range(1, 120)]
    public int ServerSelectionTimeoutSeconds { get; set; } = 5;

    /// <summary>Seed a default set of categories when the categories collection is empty.</summary>
    public bool SeedDefaultCategories { get; set; } = true;
}
