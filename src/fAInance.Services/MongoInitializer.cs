using fAInance.Services.Options;
using fAInance.Services.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace fAInance.Services;

/// <summary>
/// Creates indexes and (optionally) seeds default categories once MongoDB is reachable.
/// Runs in the background so the web app starts immediately even when the database is down,
/// and retries until the database becomes available.
/// </summary>
internal sealed class MongoInitializer(
    IServiceProvider services,
    IOptions<MongoDbOptions> options,
    ILogger<MongoInitializer> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var warned = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = services.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<MongoContext>();
                await context.EnsureIndexesAsync(stoppingToken);

                if (options.Value.SeedDefaultCategories)
                    await scope.ServiceProvider.GetRequiredService<ICategoryService>().EnsureDefaultsAsync(stoppingToken);

                logger.LogInformation("MongoDB ready at database '{Database}'.", options.Value.DatabaseName);
                return;
            }
            catch (Exception ex) when (MongoContext.IsConnectionFailure(ex))
            {
                if (!warned)
                {
                    logger.LogError(
                        "Cannot reach MongoDB at {ConnectionString}. Start the server (e.g. 'docker compose up -d') " +
                        "or fix MongoDb:ConnectionString in appsettings.json. Retrying every {Delay}s…",
                        options.Value.ConnectionString, RetryDelay.TotalSeconds);
                    warned = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "MongoDB initialisation failed.");
                return;
            }

            try
            {
                await Task.Delay(RetryDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
