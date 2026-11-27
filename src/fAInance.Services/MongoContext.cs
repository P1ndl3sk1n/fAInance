using fAInance.Services.Entities;
using fAInance.Services.Options;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace fAInance.Services;

/// <summary>
/// Thin holder for the MongoDB database and typed collections. Services use it directly —
/// there is intentionally no repository layer.
/// </summary>
public class MongoContext
{
    public MongoContext(IOptions<MongoDbOptions> options)
    {
        var settings = options.Value;
        var client = new MongoClient(settings.ConnectionString);
        Database = client.GetDatabase(settings.DatabaseName);
        Categories = Database.GetCollection<Category>(settings.CategoriesCollection);
        Transactions = Database.GetCollection<Transaction>(settings.TransactionsCollection);
    }

    public IMongoDatabase Database { get; }
    public IMongoCollection<Category> Categories { get; }
    public IMongoCollection<Transaction> Transactions { get; }

    /// <summary>True when <paramref name="id"/> is a well-formed ObjectId string.</summary>
    public static bool IsValidId(string? id) => !string.IsNullOrWhiteSpace(id) && ObjectId.TryParse(id, out _);

    public async Task EnsureIndexesAsync(CancellationToken cancellationToken = default)
    {
        await Categories.Indexes.CreateOneAsync(
            new CreateIndexModel<Category>(
                Builders<Category>.IndexKeys.Ascending(c => c.Type).Ascending(c => c.NameNormalized),
                new CreateIndexOptions { Unique = true, Name = "ux_type_name" }),
            cancellationToken: cancellationToken);

        await Transactions.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<Transaction>(
                Builders<Transaction>.IndexKeys.Descending(t => t.Date),
                new CreateIndexOptions { Name = "ix_date" }),
            new CreateIndexModel<Transaction>(
                Builders<Transaction>.IndexKeys.Ascending(t => t.CategoryId),
                new CreateIndexOptions { Name = "ix_category" })
        ], cancellationToken);
    }
}
