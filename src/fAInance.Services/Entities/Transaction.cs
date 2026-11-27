using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace fAInance.Services.Entities;

/// <summary>
/// A single money movement: income received or an expense paid.
/// </summary>
public class Transaction
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Always positive; the direction comes from <see cref="Type"/>.</summary>
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Amount { get; set; }

    [BsonRepresentation(BsonType.String)]
    public TransactionType Type { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    public string CategoryId { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>The day the transaction happened (stored as UTC midnight).</summary>
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Date { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
