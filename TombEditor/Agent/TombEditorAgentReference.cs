#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Navigation;
using TombEditor.Composition;
using TombEditor.Modes;
using TombEditor.Viewport;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;

namespace TombEditor.Agent;

/// <summary>
/// The command reference of Tomb Editor for agents (<c>docs/agents/tombeditor-commands.md</c>): the commands that an agent can reach, with the English texts, from a catalog
/// that is composed without the window, a level or a graphics device, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// The catalog holds the command groups of <see cref="TombEditorServiceCollectionExtensions.AddTombEditorCommandGroups"/> and the history, which declare every command that
/// <see cref="TombEditorAgentRules"/> lists; the interactive commands of the menus, the keys and the palette are left out, because an agent never reaches them. No command of
/// it runs: no level is open, and the services that only a run reads refuse every call (<see cref="DescribeOnlyService"/>). A listed command that the catalog lacks
/// fails <see cref="Create"/>.
/// </remarks>
public static class TombEditorAgentReference
{
    /// <summary>
    /// Creates the reference.
    /// </summary>
    /// <returns>The reference, with every listed command.</returns>
    /// <exception cref="InvalidOperationException">The English texts were not found beside the program, or the catalog lacks a listed command.</exception>
    public static AgentToolReference Create()
    {
        using ServiceProvider provider = CreateServices().BuildServiceProvider();

        var host = provider.GetRequiredService<CommandHost>();

        return new AgentToolReference(AgentTools.TombEditor, TombEditorAgentDefinition.Instructions, TombEditorAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors])
            .RequireEvery([.. TombEditorAgentRules.CommandIds, .. TombEditorAgentRules.FullControlOnly]);
    }

    // The container of the catalog: the command host, the history and the command groups with their services, over a session host that never opens a level.
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish()));
        services.AddSingleton(DescribeOnlyService.For<IClipboardQuery>());
        services.AddSingleton(DescribeOnlyService.For<ISettings>());
        services.AddSingleton(DescribeOnlyService.For<IModeService>());
        services.AddSingleton(DescribeOnlyService.For<IViewportService>());
        services.AddSingleton<InteractiveCommandStates>();
        services.AddSingleton<InteractiveCommandRunner>();
        services.AddTombEditorMessenger();
        services.AddLevelSessionServices();
        services.AddWorkbenchCommands();
        services.AddCommandGroup<TombEditorUndoContributor>();

        // The command groups, as AddTombEditor registers them, over services that refuse every call where a command reaches past the open level: to the level files and to what the
        // user sees in the 3D view.
        services.AddSingleton(DescribeOnlyService.For<ILevelFileServices>());
        services.AddSingleton(DescribeOnlyService.For<ICurrentViewServices>());

        // The journal of the steps of an agent, which edit.session-summary reads; the agent registrations keep it in the program, and here it stays empty.
        services.AddSingleton(static _ => new AgentSessionJournal<UndoStepChanges>());
        services.AddTombEditorCommandGroups();

        return services;
    }
}
