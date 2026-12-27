#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TombEditor.Commands;
using TombEditor.Features.Extensions;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;

namespace TombEditor.Composition;

/// <summary>
/// The key bindings slice of the composition root: the keys of the commands, the file of the keys that the user changed, and the texts of the shortcuts.
/// </summary>
public static class TombEditorKeyBindingsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the key bindings of the commands (<see cref="TombEditorKeyContributor"/>) and of the commands of the extensions (<see cref="ExtensionKeyContributor"/>), loaded on demand, the shortcut texts (<see cref="ShortcutTexts"/>) and the keys of the split
    /// highlight (<see cref="SplitHighlightKeys"/>).
    /// </summary>
    /// <param name="services">The service collection, with the command host slice and the host of the extensions.</param>
    /// <param name="overridesFile">The full path of the file of the keys that the user changed.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// <see cref="TombEditorKeys.StartAsync"/>, which the main window calls, loads the keys, attaches the router (the only path of a key) and starts the shortcut texts, the keys of the
    /// split highlight and the reporter of the commands that fail. The keys that the user saved in the XML configuration reach the file of the key bindings through
    /// <c>HotkeyMigrationStartup</c>, which the program runs at its start.
    /// </para>
    /// <para>
    /// Tomb Editor can run several instances on one configuration: the store takes the turn on the file for a save and merges with what the file holds then, so a rebinding in one
    /// instance is not taken back by another. It is registered by itself because the start of the shortcuts reads why a file was refused from it.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditorKeyBindings(this IServiceCollection services, string overridesFile)
    {
        services.AddSingleton<SharedKeyBindingOverrideStore>(provider => new TombEditorKeyBindingOverrideStore(overridesFile, provider.GetService<ILoggerFactory>()?.CreateLogger("TombEditor.KeyBindings")));
        services.AddWorkbenchKeyBindings(overridesFile, static provider => provider.GetRequiredService<SharedKeyBindingOverrideStore>());
        services.AddSingleton<TombEditorKeyContributor>();
        services.AddSingleton<IKeyBindingContributor>(static provider => provider.GetRequiredService<TombEditorKeyContributor>());
        services.AddKeyBindingContributor<ExtensionKeyContributor>();
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton<SplitHighlightKeys>();
        services.AddSingleton<TombEditorKeys>();

        return services;
    }
}
