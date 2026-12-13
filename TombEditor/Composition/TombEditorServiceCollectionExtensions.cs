#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using NLog.Extensions.Logging;
using System;
using TombEditor.Commands;
using TombEditor.Settings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the editor accessor, the focus probe of the key bindings, the command host of the workbench, the legacy commands and the key bindings of the editor.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> to use <see cref="Editor.Instance"/>; a test gives the editor it owns.</param>
    /// <param name="keyBindingsFile">The full path of the file of the keys that the user changed, or <see langword="null"/> for <c>TombEditorKeyBindings.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// Every registration is lazy: nothing is created until a service is asked for, so batch mode and a second instance, which build the container and never
    /// use the host, create no service of the root (they still load the assemblies of the workbench when this method runs). The container is built before the
    /// <see cref="Editor"/> exists, so the editor comes through the <see cref="EditorAccessor"/>.
    /// </para>
    /// <para>
    /// The editor is never registered, and neither are the narrow interfaces that it implements (<c>TombEditor.Services</c>): a service that the container makes from a
    /// factory belongs to the container, which would dispose the editor with itself, and a contributor that took a view could not be resolved before the editor exists.
    /// A contributor takes the <see cref="EditorAccessor"/> and reads the editor, as the interface it needs, when a command runs.
    /// </para>
    /// <para>
    /// The focus probe is registered before <c>AddWorkbenchWpf</c>, which keeps what is there (see <see cref="TombEditorEditingFocus"/>). Every command is declared Global (see
    /// <see cref="TombEditorKeyContributor"/>), so the probe serves the text rule of the key gate and the commands that are migrated later.
    /// </para>
    /// <para>
    /// The key bindings are declared (<see cref="TombEditorKeyContributor"/>) and loaded on demand, but nothing routes a key to the host yet: the old filter of the main window is still the
    /// only path of a key, and the commands of the host (<see cref="LegacyCommandContributor"/>) are not bound to a menu or a button either. The pieces of the switch are registered and
    /// wait for it: the shortcut texts (<see cref="ShortcutTexts"/>) and the reporter of the commands that fail (<see cref="CommandFailureReporter"/>); <see cref="TombEditorKeys.StartAsync"/> starts
    /// them with the router. The keys that the user saved in the XML configuration reach the file of the key bindings through <c>HotkeyMigrationStartup</c>, which the program does not run
    /// yet (the same change that makes the file the only store of the keys calls it).
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditor(this IServiceCollection services, Func<Editor?>? getEditor = null, string? keyBindingsFile = null)
    {
        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(getEditor is null ? new EditorAccessor() : new EditorAccessor(getEditor));

        services.AddSingleton<IEditorFocusProbe, TombEditorEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddCommandContributor<LegacyCommandContributor>();

        // Tomb Editor can run several instances on one configuration: the store takes the turn on the file for a save and merges with what the file holds then, so a rebinding in one
        // instance is not taken back by another. It is registered by itself because the start of the shortcuts reads why a file was refused from it.
        string overridesFile = keyBindingsFile ?? TombEditorUserData.KeyBindingsFile;

        services.AddSingleton(provider => new SharedKeyBindingOverrideStore(overridesFile, provider.GetService<ILoggerFactory>()?.CreateLogger("TombEditor.KeyBindings")));
        services.AddWorkbenchKeyBindings(overridesFile, static provider => provider.GetRequiredService<SharedKeyBindingOverrideStore>());
        services.AddKeyBindingContributor<TombEditorKeyContributor>();
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton(static provider => new CommandFailureReporter(provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<IMessageService>(), "Tomb Editor"));

        return services;
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of Tomb Editor failed.")
        };
}
