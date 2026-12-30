#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using WadTool.Commands;
using WadTool.ExtensionHosting;
using WadTool.Extensions;

namespace WadTool.Composition;

/// <summary>
/// The extensions slice of the composition root: what finds the extensions, starts them, and brings their commands to the main window.
/// </summary>
public static class WadToolExtensionsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the host of the extensions with the services of WadTool and what they learn about the open wads, their commands, their menu and their page in the options. The host finds and starts nothing by itself: the program does
    /// both before the main window is made.
    /// </summary>
    /// <param name="services">The service collection, with the workspace of the open wads, the settings session, the notifications, the command host and the contributors of the commands.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>A command gets the key that its extension would like only when WadTool has not given it to a command of its own, and when the user does not need it to type (<see cref="TextFieldKeys.LeaveFree"/>).</remarks>
    public static IServiceCollection AddWadToolExtensions(this IServiceCollection services)
    {
        services.TryAddSingleton(static _ => new ExtensionEnvironment(
            SuiteUserData.WadTool, "WadTool", SuiteUserData.ExtensionsFolder, SuiteUserData.ExtensionDataFolder, static () => AppLocalization.Instance.LanguageTag)
        {
            SuppliedFolder = SuiteUserData.SuppliedExtensionsFolder,
            ProgramLibrary = typeof(IOpenWads).Assembly,
            MoreLibraries = [typeof(ExtensionWindow).Assembly],
            LogFile = Logging.LogFileName
        });
        services.TryAddSingleton<IOpenWads, OpenWads>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IOpenWads>()));
        services.TryAddSingleton<IWadSelection, SelectedWadObjects>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IWadSelection>()));
        services.TryAddSingleton<WadFileRuns>();

        // These two work with the shell, which needs the extensions itself, so they are made when an extension gets them.
        services.TryAddSingleton<IWadFiles, WadFilesByPath>();
        services.AddSingleton(static provider => ExtensionService.CreateForEach(_ => provider.GetRequiredService<IWadFiles>()));
        services.TryAddSingleton<IReferenceLevel, ReferenceLevelReader>();
        services.AddSingleton(static provider => ExtensionService.CreateForEach(_ => provider.GetRequiredService<IReferenceLevel>()));

        services.TryAddSingleton<IWadModels, WadModels>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IWadModels>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<IWadEdits>(extension => ActivatorUtilities.CreateInstance<WadEdits>(provider, extension)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<IOwnWadData>(extension => ActivatorUtilities.CreateInstance<OwnWadData>(provider, extension)));
        services.TryAddSingleton<IExtensionMessages, WadToolExtensionMessages>();
        services.TryAddSingleton<WadToolExtensionSettings>();
        services.TryAddSingleton<IExtensionSettings>(static provider => provider.GetRequiredService<WadToolExtensionSettings>());
        services.TryAddSingleton<IExtensionWindowSettings>(static provider => provider.GetRequiredService<WadToolExtensionSettings>());
        services.TryAddSingleton<IProgramActivity, WadActivity>();
        services.AddProgramCommandValues(static provider => ActivatorUtilities.CreateInstance<WadCommandValues>(provider).GetAll());

        services.AddExtensionHosting();
        services.AddGameDataForExtensions();
        services.AddExtensionCommands(static provider =>
            [provider.GetRequiredService<WadToolCommandContributor>(), provider.GetRequiredService<WadToolUndoContributor>()], TextFieldKeys.LeaveFree);
        services.AddExtensionSurfaces();
        services.AddExtensionsMenu();
        services.AddExtensionWindows();
        services.AddExtensionPanels();

        return services;
    }
}
