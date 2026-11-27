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
        var clientSettings = MongoClientSettings.FromConnectionString(settings.ConnectionString);
        // Fail fast (instead of the driver's 30s default) when the server is down.
        clientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(settings.ServerSelectionTimeoutSeconds);
        var client = new MongoClient(clientSettings);
        ConnectionString = settings.ConnectionString;
        Database = client.GetDatabase(settings.DatabaseName);
        Categories = Database.GetCollection<Category>(settings.CategoriesCollection);
        Transactions = Database.GetCollection<Transaction>(settings.TransactionsCollection);
    }

    public string ConnectionString { get; }
    public IMongoDatabase Database { get; }
    public IMongoCollection<Category> Categories { get; }
    public IMongoCollection<Transaction> Transactions { get; }

    /// <summary>True when <paramref name="id"/> is a well-formed ObjectId string.</summary>
    public static bool IsValidId(string? id) => !string.IsNullOrWhiteSpace(id) && ObjectId.TryParse(id, out _);

    /// <summary>
    /// True when <paramref name="exception"/> means the MongoDB server could not be reached
    /// (server down, wrong host/port, network problem) rather than a bug or a business-rule failure.
    /// </summary>
    public static bool IsConnectionFailure(Exception? exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is MongoConnectionException)
                return true;
            // Server-selection timeouts are plain TimeoutExceptions thrown by the driver.
            if (ex is TimeoutException && ex.Source?.StartsWith("MongoDB", StringComparison.Ordinal) == true)
                return true;
        }
        return false;
    }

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
