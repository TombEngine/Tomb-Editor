using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Extensions.Hosting;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Registers the services for extensions that the programs for levels and wads share.
/// </summary>
public static class GameDataServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IEngineCatalog"/> and gives it to the extensions.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddGameDataForExtensions(this IServiceCollection services)
    {
        services.TryAddSingleton<IEngineCatalog, EngineCatalog>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IEngineCatalog>()));

        return services;
    }
}
