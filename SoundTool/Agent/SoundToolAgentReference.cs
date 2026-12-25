#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Undo;
using SoundTool.Commands;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using System;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Agent;

/// <summary>
/// The command reference of SoundTool for agents (<c>docs/agents/soundtool-commands.md</c>): the commands that an agent can reach, with the English texts, from a catalog that
/// is composed without the window, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// The catalog holds the commands of <see cref="SoundToolCommandContributor"/>, from which <see cref="SoundToolAgentRules"/> takes every query and action it does not
/// withhold, over a view model with an empty catalog and the default settings; the undo commands, which no agent reaches, are left out. No command of it runs: the dialogs,
/// the messages, the clipboard and the player refuse every call (<see cref="DescribeOnlyService"/>), and so does a change of the settings.
/// </remarks>
public static class SoundToolAgentReference
{
    /// <summary>
    /// Creates the reference.
    /// </summary>
    /// <returns>The reference.</returns>
    /// <exception cref="InvalidOperationException">The English texts were not found beside the program.</exception>
    public static AgentToolReference Create()
    {
        using ServiceProvider provider = CreateServices().BuildServiceProvider();

        var host = provider.GetRequiredService<CommandHost>();

        return new AgentToolReference(AgentTools.SoundTool, SoundToolAgentDefinition.Instructions, SoundToolAgentDefinition.CreatePermissions(host), [.. host.Catalog.Descriptors]);
    }

    // The container of the catalog: the view model that the commands run on, the command host and the contributor of the commands.
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish()));
        services.AddSingleton<ISoundToolSettingsStore>(new DefaultSettings());
        services.AddSingleton(DescribeOnlyService.For<ISoundToolDialogs>());
        services.AddSingleton(DescribeOnlyService.For<IMessageService>());
        services.AddSingleton(DescribeOnlyService.For<ISoundClipboard>());
        services.AddSingleton(DescribeOnlyService.For<ISoundPlayer>());
        services.AddSingleton(new UndoTracker().CreateHistory("catalog"));
        services.AddSingleton<MainViewModel>();
        services.AddWorkbenchCommands();
        services.AddCommandContributor<SoundToolCommandContributor>();

        return services;
    }

    // The settings of a user who changed nothing; the view model reads them when it is made, and only a run of a command would change them.
    private sealed class DefaultSettings : ISoundToolSettingsStore
    {
        public SoundToolSettings Current { get; } = new();

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        public void Update(Func<SoundToolSettings, SoundToolSettings> change)
            => throw new InvalidOperationException("The settings of a command catalog that is composed to be described never change.");

        public void Flush()
        { }
    }
}
