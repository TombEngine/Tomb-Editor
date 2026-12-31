#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SoundTool.Commands;
using SoundTool.ExtensionHosting;
using SoundTool.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF;
using ExtensionWindow = TombLib.Extensions.Wpf.ExtensionWindow;

namespace SoundTool.Composition;

/// <summary>
/// The extensions slice of the composition root: what finds the extensions, starts them, and brings their commands to the main window.
/// </summary>
public static class SoundToolExtensionsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the host of the extensions with the services of SoundTool and what they do with the open catalog, their commands, their menu and their page in the options. The host finds and
    /// starts nothing by itself: the program does both before the main window is made.
    /// </summary>
    /// <param name="services">The service collection, with the view model of the main window, the settings, the command host and the contributors of the commands.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>A command gets the key that its extension would like only when SoundTool has not given it to a command of its own, and when the user does not need it to type (<see cref="TextFieldKeys.LeaveFree"/>).</remarks>
    public static IServiceCollection AddSoundToolExtensions(this IServiceCollection services)
    {
        services.TryAddSingleton(static _ => new ExtensionEnvironment(
            SuiteUserData.SoundTool, "SoundTool", SuiteUserData.ExtensionsFolder, SuiteUserData.ExtensionDataFolder, static () => AppLocalization.Instance.LanguageTag)
        {
            SuppliedFolder = SuiteUserData.SuppliedExtensionsFolder,
            ProgramLibrary = typeof(IOpenCatalog).Assembly,
            MoreLibraries = [typeof(ExtensionWindow).Assembly],
            LogFile = Logging.LogFileName
        });
        services.TryAddSingleton<IOpenCatalog, OpenCatalog>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IOpenCatalog>()));
        services.TryAddSingleton<ISoundSelection, SoundSelection>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ISoundSelection>()));
        services.TryAddSingleton<SoundFileRuns>();
        services.TryAddSingleton<ICatalogFiles, CatalogFiles>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ICatalogFiles>()));
        services.TryAddSingleton<IMainSfxFiles, MainSfxFiles>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IMainSfxFiles>()));
        services.TryAddSingleton<ISampleFiles, SampleFiles>();
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ISampleFiles>()));
        services.TryAddSingleton<SoundEditCheck>();
        services.AddSingleton(static provider => ExtensionService.CreateForEach<ISoundEdits>(extension => ActivatorUtilities.CreateInstance<SoundEdits>(provider, extension)));
        services.AddSingleton<SoundToolExtensionMessages>();
        services.TryAddSingleton<IExtensionMessages>(static provider => provider.GetRequiredService<SoundToolExtensionMessages>());
        services.TryAddSingleton<SoundToolExtensionSettings>();
        services.TryAddSingleton<IExtensionSettings>(static provider => provider.GetRequiredService<SoundToolExtensionSettings>());
        services.TryAddSingleton<IExtensionWindowSettings>(static provider => provider.GetRequiredService<SoundToolExtensionSettings>());
        services.TryAddSingleton<IProgramActivity, OpenWindow>();
        services.AddProgramCommandValues(static provider => ActivatorUtilities.CreateInstance<SoundCommandValues>(provider).GetAll());

        services.AddExtensionHosting();
        services.AddGameDataForExtensions();
        services.AddExtensionCommands(static provider =>
            [provider.GetRequiredService<SoundToolCommandContributor>(), provider.GetRequiredService<SoundToolUndoContributor>()], TextFieldKeys.LeaveFree);
        services.AddExtensionSurfaces();
        services.AddExtensionsMenu();
        services.AddExtensionWindows();
        services.AddExtensionPanels();

        return services;
    }
}
