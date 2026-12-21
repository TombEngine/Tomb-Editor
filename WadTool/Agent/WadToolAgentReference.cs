#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Composition;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Agent;

/// <summary>
/// The command reference of WadTool for agents (<c>docs/agents/wadtool-commands.md</c>): the commands that an agent can reach, with the English texts, from a catalog that is
/// composed without the window, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// The catalog holds the two contributors of <see cref="WadToolServiceCollectionExtensions.AddWadToolCommandContributors"/> that declare every command that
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

    // The container of the catalog: the settings in memory, the dialogs that refuse every call, the command host and the contributors with the tool object and the
    // operations that the commands run.
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish()));
        services.AddSingleton(WadToolSettingsSession.CreateDetached(new Configuration()));
        services.AddSingleton(DescribeOnlyService.For<IWadToolDialogs>());
        services.AddSingleton(DescribeOnlyService.For<IWadFilePrompts>());
        services.AddSingleton(DescribeOnlyService.For<IWadObjectPrompts>());
        services.AddSingleton(DescribeOnlyService.For<IEditorLauncher>());
        services.AddSingleton<UserRunActivity>();
        services.AddWorkbenchCommands();
        services.AddWadToolCommandContributors();

        return services;
    }
}
