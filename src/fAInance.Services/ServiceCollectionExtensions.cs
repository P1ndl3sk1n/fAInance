using fAInance.Services.Options;
using fAInance.Services.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace fAInance.Services;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers MongoDB options, the Mongo context and the fAInance business services.</summary>
    public static IServiceCollection AddFinanceServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<MongoDbOptions>()
            .Bind(configuration.GetSection(MongoDbOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<MongoContext>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ITransactionService, TransactionService>();
        services.AddHostedService<MongoInitializer>();

        return services;
    }
}
