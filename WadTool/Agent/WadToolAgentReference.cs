#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Undo;
using System;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;
using WadTool.Features.Main;
using WadTool.History;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Agent;

/// <summary>
/// The command reference of WadTool for agents (<c>docs/agents/wadtool-commands.md</c>): the commands that an agent can reach, with the English texts, from a catalog that is
/// composed without the window, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// The catalog holds the two contributors of <see cref="Composition.WadToolServiceCollectionExtensions.AddWadTool"/> that declare every command that
/// <see cref="WadToolAgentRules"/> lists, over a tool object with no wad and settings in memory; the undo commands, which no agent reaches, are left out. No command of it
/// runs: the dialogs refuse every call (<see cref="DescribeOnlyService"/>). A listed command that the catalog lacks fails <see cref="Create"/>.
/// </remarks>
public static class WadToolAgentReference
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

        return new AgentToolReference(AgentTools.WadTool, WadToolAgentDefinition.Instructions, WadToolAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors])
            .RequireEvery(WadToolAgentRules.CommandIds);
    }

    // The container of the catalog: the tool object and the operations that the commands run, the command host and the two contributors.
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish()));
        services.AddSingleton(WadToolSettingsSession.CreateDetached(new Configuration()));
        services.AddSingleton(static provider => new WadToolClass(provider.GetRequiredService<WadToolSettingsSession>()));
        services.AddSingleton<IWadDocument>(static provider => provider.GetRequiredService<WadToolClass>());
        services.AddSingleton<IWadSelection>(static provider => provider.GetRequiredService<WadToolClass>());
        services.AddSingleton(DescribeOnlyService.For<IWadToolDialogs>());
        services.AddSingleton<UserRunActivity>();
        services.AddSingleton(new WadHistoryOptions());
        services.AddSingleton(new UndoTracker());
        services.AddSingleton<WadHistory>();
        services.AddSingleton<WadToolShell>();
        services.AddSingleton<WadFileService>();
        services.AddSingleton<WadContentService>();
        services.AddWorkbenchCommands();
        services.AddCommandContributor<WadToolCommandContributor>();
        services.AddCommandContributor<WadContentCommandContributor>();

        return services;
    }
}
