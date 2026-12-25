#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Linq;
using TombEditor.Agent;
using TombEditor.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The command host slice of the composition root: the command host of the workbench with the undo commands of the editor.
/// </summary>
public static class TombEditorCommandHostServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the focus probe of the key bindings, the WPF services of the workbench, the command host, the undo commands and the reporter of the commands that fail.
    /// </summary>
    /// <param name="services">The service collection, with the editor accessor and the level session host.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// The focus probe is registered before <c>AddWorkbenchWpf</c>, which keeps what is there (see <see cref="TombEditorEditingFocus"/>). Every command is declared Global (see
    /// <see cref="TombEditorKeyContributor"/>), so the probe serves the text rule of the key gate and the commands that are migrated later.
    /// </para>
    /// <para>
    /// The commands of the host are what the menu, the toolbar, the view models and the context menus run; the command groups declare the entries of the table (<see cref="CommandHandler"/>), each
    /// through the group that claims it (<see cref="TombEditorServiceCollectionExtensions.AddTombEditorCommandGroups"/>). <see cref="TombEditorUndoContributor"/> gives the host
    /// <c>edit.undo</c> and <c>edit.redo</c> over the history of the editor, declares the interactive <c>Undo</c> and <c>Redo</c>, which play the same history, as a command group does, and makes every command run of the host one undo step. The
    /// reporter (<see cref="CommandFailureReporter"/>) tells the user about a command that failed.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditorCommandHost(this IServiceCollection services)
    {
        services.AddSingleton<IEditorFocusProbe, TombEditorEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.TryAddSingleton<InteractiveCommandRunner>();
        services.AddCommandGroup<TombEditorUndoContributor>();
        services.AddSingleton(static provider => new CommandFailureReporter(provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<IMessageService>(), "Tomb Editor"));

        return services;
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            CannotBeUndone = static id => TombEditorAgentRules.CannotBeUndone.Contains(id),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of Tomb Editor failed.")
        };
}
