using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace fAInance.Services.Entities;

/// <summary>
/// A user-defined bucket for transactions, e.g. "Groceries" (expense) or "Salary" (income).
/// </summary>
public class Category
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Lower-cased name, used for the case-insensitive uniqueness index.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string NameNormalized { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.String)]
    public TransactionType Type { get; set; }

    /// <summary>Optional hex colour (e.g. "#4caf50") used for badges in the UI.</summary>
    public string? Color { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
