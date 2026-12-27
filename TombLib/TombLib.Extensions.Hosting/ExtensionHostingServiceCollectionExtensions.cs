using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Registers the host of the extensions of a program.
/// </summary>
public static class ExtensionHostingServiceCollectionExtensions
{
    /// <summary>
    /// Registers what finds the extensions, starts them and gives them the services that every program has. The host finds and starts nothing by itself.
    /// </summary>
    /// <param name="services">
    /// The service collection. The program registers beside it its <see cref="ExtensionEnvironment"/>, <see cref="IExtensionMessages"/> and <see cref="IExtensionSettings"/>, and an
    /// <see cref="ExtensionService"/> for each service that only it has.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionHosting(this IServiceCollection services)
    {
        services.TryAddSingleton<ExtensionNotices>();
        services.TryAddSingleton<ExtensionProgram>();
        services.TryAddSingleton<IProgram>(static provider => provider.GetRequiredService<ExtensionProgram>());
        services.TryAddSingleton<CommandStateRequests>();
        services.TryAddSingleton<ICommandStates>(static provider => provider.GetRequiredService<CommandStateRequests>());
        services.TryAddSingleton<ExtensionServicesFactory>();
        services.TryAddSingleton<ExtensionStarter>();
        services.TryAddSingleton<ExtensionHost>();
        services.TryAddSingleton(static provider => new ExtensionCommands(provider.GetRequiredService<ExtensionHost>().Running));

        return services;
    }
}
