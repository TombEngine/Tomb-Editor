#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.View;

namespace TombEditor.Composition;

/// <summary>
/// Registers the bodies of the interactive commands.
/// </summary>
public static class TombEditorInteractiveCommandsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the classes that hold the bodies of the interactive commands, each one per level session. The command table asks the open session for them when a command runs.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorInteractiveCommands(this IServiceCollection services)
    {
        services.TryAddScoped<GeneralInteractiveCommands>();
        services.TryAddScoped<LightInteractiveCommands>();
        services.TryAddScoped<NavigationInteractiveCommands>();
        services.TryAddScoped<PortalInteractiveCommands>();
        services.TryAddScoped<SettingsInteractiveCommands>();
        services.TryAddScoped<TexturingInteractiveCommands>();
        services.TryAddScoped<ViewInteractiveCommands>();
        services.TryAddScoped<WindowInteractiveCommands>();

        return services;
    }
}
