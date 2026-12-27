using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Registers what shows the extensions of a program: their menu, their icons and their page in the options.
/// </summary>
public static class ExtensionSurfacesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the icons and the page.
    /// </summary>
    /// <param name="services">The service collection, with the host of the extensions.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionSurfaces(this IServiceCollection services)
    {
        services.TryAddSingleton<ExtensionIcons>();
        services.TryAddTransient<ExtensionsViewModel>();

        return services;
    }

    /// <summary>
    /// Registers what fills the menu.
    /// </summary>
    /// <param name="services">The service collection, with <see cref="AddExtensionSurfaces"/>, the command host and the texts of the shortcuts.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionsMenu(this IServiceCollection services)
    {
        services.TryAddSingleton<ExtensionsMenu>();

        return services;
    }
}
