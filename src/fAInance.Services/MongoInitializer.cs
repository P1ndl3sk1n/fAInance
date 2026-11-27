using fAInance.Services.Options;
using fAInance.Services.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace fAInance.Services;

/// <summary>
/// Runs once at startup: creates indexes and (optionally) seeds default categories.
/// If MongoDB is unreachable it logs an error instead of crashing the app.
/// </summary>
internal sealed class MongoInitializer(
    IServiceProvider services,
    IOptions<MongoDbOptions> options,
    ILogger<MongoInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<MongoContext>();
            await context.EnsureIndexesAsync(cancellationToken);

            if (options.Value.SeedDefaultCategories)
                await scope.ServiceProvider.GetRequiredService<ICategoryService>().EnsureDefaultsAsync(cancellationToken);

            logger.LogInformation("MongoDB ready at database '{Database}'.", options.Value.DatabaseName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex,
                "Could not initialise MongoDB at {ConnectionString}. Is the server running? (docker compose up -d)",
                options.Value.ConnectionString);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
