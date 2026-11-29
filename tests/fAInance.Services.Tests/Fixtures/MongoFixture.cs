using EphemeralMongo;
using fAInance.Services.Options;
using MongoDB.Driver;

namespace fAInance.Services.Tests.Fixtures;

/// <summary>
/// Starts one throw-away <c>mongod</c> (via EphemeralMongo) for the whole "Mongo" test collection.
/// MongoDB binaries are downloaded on first use and cached in the local application data folder.
/// Each test gets its own database through <see cref="CreateContextAsync"/>, so tests stay isolated
/// while sharing a single server process.
/// </summary>
public sealed class MongoFixture : IAsyncLifetime
{
    private IMongoRunner? _runner;

    public string ConnectionString =>
        _runner?.ConnectionString ?? throw new InvalidOperationException("MongoDB has not been started.");

    public async Task InitializeAsync()
    {
        _runner = await MongoRunner.RunAsync(new MongoRunnerOptions
        {
            AdditionalArguments =
            [
                "--quiet",
                "--wiredTigerCacheSizeGB", "0.25",
                "--setParameter", "diagnosticDataCollectionEnabled=false"
            ]
        });
    }

    public Task DisposeAsync()
    {
        _runner?.Dispose();
        return Task.CompletedTask;
    }

    /// <summary>Creates a <see cref="MongoContext"/> on a fresh, uniquely named database with all indexes in place.</summary>
    public async Task<MongoContext> CreateContextAsync()
    {
        var options = new MongoDbOptions
        {
            ConnectionString = ConnectionString,
            DatabaseName = $"fainance_test_{Guid.NewGuid():N}",
            SeedDefaultCategories = false
        };

        var context = new MongoContext(Microsoft.Extensions.Options.Options.Create(options));
        await context.EnsureIndexesAsync();
        return context;
    }

    public static Task DropDatabaseAsync(MongoContext context) =>
        context.Database.Client.DropDatabaseAsync(context.Database.DatabaseNamespace.DatabaseName);
}

/// <summary>All test classes in this collection share one <see cref="MongoFixture"/> (one mongod process).</summary>
[CollectionDefinition(Name)]
public sealed class MongoCollection : ICollectionFixture<MongoFixture>
{
    public const string Name = "Mongo";
}

/// <summary>
/// Base class for tests that need MongoDB. xUnit creates a new instance per test, so every test
/// runs against its own empty database, which is dropped afterwards.
/// Derived classes must be marked <c>[Collection(MongoCollection.Name)]</c> (xUnit v2 does not inherit it).
/// </summary>
public abstract class MongoTestBase(MongoFixture fixture) : IAsyncLifetime
{
    protected MongoFixture Fixture { get; } = fixture;
    protected MongoContext Context { get; private set; } = null!;

    public virtual async Task InitializeAsync() => Context = await Fixture.CreateContextAsync();

    public virtual Task DisposeAsync() => MongoFixture.DropDatabaseAsync(Context);
}
