#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombEditor.Commands;
using TombEditor.Events;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Composition;

/// <summary>
/// The surfaces slice of the composition root: what the menu items and the buttons run, the rules of their state, and the notices that tell them to ask the rules again.
/// </summary>
public static class TombEditorSurfacesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the clipboard query, the rules of the state of the commands (<see cref="InteractiveCommandStates"/>), the commands that the surfaces bind (<see cref="EditorSurfaceBindings"/>,
    /// <see cref="HostedCommands"/>) the relay that tells them when to ask the rules again (<see cref="CommandStateRelay"/>), and the commands of the main window (<see cref="WindowCommands"/>).
    /// </summary>
    /// <param name="services">The service collection, with the command host slice and the key bindings slice.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>A test registers a clipboard query of its own first.</remarks>
    public static IServiceCollection AddTombEditorSurfaces(this IServiceCollection services)
    {
        services.TryAddSingleton<IClipboardQuery, ClipboardQuery>();
        services.AddSingleton<InteractiveCommandStates>();
        services.AddSingleton(static provider => new HostCommands(provider.GetRequiredService<CommandHost>()));
        services.AddSingleton(static provider => new CommandStateRelay(
            provider.GetRequiredService<CommandHost>(),
            provider.GetRequiredService<InteractiveCommandStates>(),
            provider.GetRequiredService<ViewMessages>(),
            provider.GetService<IUiDispatcher>()));
        services.AddSingleton<EditorSurfaceBindings>();
        services.AddSingleton<WindowCommands>();

        return services;
    }
}
