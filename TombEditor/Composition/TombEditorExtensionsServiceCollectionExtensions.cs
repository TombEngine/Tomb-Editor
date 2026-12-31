#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.ContextMenus;
using TombEditor.Features.Extensions;
using TombEditor.LevelFiles;
using TombEditor.LevelProblems;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Wpf.Extensions;

namespace TombEditor.Composition;

/// <summary>
/// The extensions slice of the composition root: what finds the extensions, starts them and gives them the services of the editor.
/// </summary>
public static class TombEditorExtensionsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the host of the extensions (<see cref="ExtensionHost"/>, one for the program) and their page in the options. The host finds and starts nothing by itself: the program does both before the main window is
    /// made, so a batch build and a start that hands its file to the running editor run no code of an extension. A batch build only takes the node catalogs of those that are turned on (<see cref="ExtensionNodeCatalogs"/>).
    /// </summary>
    /// <param name="services">The service collection, with the level session host and the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorExtensions(this IServiceCollection services)
    {
        services.TryAddSingleton<LevelIds>();
        services.TryAddSingleton<LevelReader>();
        services.TryAddSingleton<SectorReader>();
        services.TryAddSingleton<DrawnRoomReader>();
        services.TryAddSingleton<OpenLevelMark>();
        services.TryAddSingleton<OpenLevelInfo>();
        services.TryAddSingleton<IOpenLevel>(static provider => provider.GetRequiredService<OpenLevelInfo>());
        services.TryAddSingleton<LevelWadReader>();
        services.TryAddSingleton<ILevelWads, OpenLevelWads>();
        services.TryAddSingleton<ITriggerCatalog, TriggerCatalog>();
        services.TryAddSingleton<ILevelEventSets, OpenLevelEventSets>();
        services.TryAddSingleton<LevelSelection>();
        services.TryAddSingleton<ILevelSelection>(static provider => provider.GetRequiredService<LevelSelection>());
        services.TryAddSingleton<IUserActivity, UserActivity>();
        services.TryAddSingleton<LevelEditRefusals>();
        services.TryAddSingleton<ObjectValueCheck>();
        services.TryAddSingleton<ObjectSettingsCheck>();
        services.TryAddSingleton<ItemPropertyCheck>();
        services.TryAddSingleton<GhostBlockEditCheck>();
        services.TryAddScoped<FaceTextureCheck>();
        services.TryAddScoped<SectorChangeCheck>();
        services.TryAddScoped<AddedFaceCheck>();
        services.TryAddScoped<AddedFaceSteps>();
        services.TryAddScoped<SectorChangeSteps>();
        services.TryAddScoped<RoomEditCheck>();
        services.TryAddScoped<RoomSettingsCheck>();
        services.TryAddScoped<LevelSetupCheck>();
        services.TryAddScoped<LevelFileCheck>();
        services.TryAddScoped<TextureEditCheck>();
        services.TryAddScoped<EventSetCheck>();
        services.TryAddScoped<EventNodeCheck>();
        services.TryAddScoped<TriggerEditCheck>();
        services.TryAddScoped<TriggerEditSteps>();
        services.TryAddScoped<GhostBlockEditSteps>();
        services.TryAddScoped<RoomEditSteps>();
        services.TryAddScoped<PiecePlacement>();
        services.TryAddScoped<RoomWork>();
        services.TryAddScoped<LevelEditCheck>();
        services.TryAddScoped<LevelEditPreview>();
        services.TryAddScoped<LevelEditSteps>();
        services.TryAddSingleton<ToolStrokes>();
        services.TryAddSingleton<LevelTools>();
        services.TryAddSingleton<LevelMarks>();
        services.TryAddSingleton<ILevelPieces, LevelPieces>();
        services.TryAddSingleton<LevelView>();
        services.TryAddSingleton<LevelDrops>();
        services.TryAddSingleton<ILevelHistory, OpenLevelHistory>();
        services.TryAddSingleton(static provider => new LevelBuilds(
            provider.GetRequiredService<ExtensionNotices>(), provider.GetService<ExtensionRuns>(), provider.GetRequiredService<IProgramCommands>, provider.GetService<IUiDispatcher>()));
        services.TryAddSingleton<LevelCopies>();
        services.TryAddSingleton<ILevelBackups>(static provider => new LevelBackups(
            provider.GetRequiredService<IMessenger>(), provider.GetRequiredService<ExtensionNotices>(), provider.GetRequiredService<LevelCopies>().Write, provider.GetService<ExtensionRuns>(), provider.GetService<IUiDispatcher>()));
        services.TryAddSingleton<AddedLevelChecks>();
        services.TryAddSingleton<LevelProblemReader>();
        services.TryAddSingleton(static provider => new LevelCheckAccess(
            provider.GetRequiredService<AddedLevelChecks>(), provider.GetRequiredService<LevelProblemReader>(), provider.GetRequiredService<ILevelSessionHost>(),
            provider.GetRequiredService<ICurrent<ILevelProblemList>>(), provider.GetRequiredService<IOpenLevel>(), provider.GetRequiredService<ExtensionNotices>(), provider.GetRequiredService<IMessenger>(),
            provider.GetService<ExtensionRuns>(), provider.GetRequiredService<IProgramCommands>, provider.GetService<IUiDispatcher>()));

        // After the checks of the program, which are registered with the list of the problems.
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ILevelCheckSource, ExtensionCheckSource>());
        services.TryAddSingleton<IEnemyWays>(static provider => ActivatorUtilities.CreateInstance<EnemyWays>(provider, GetWayRefusals(provider)));
        services.TryAddScoped<LevelGround>();
        services.TryAddSingleton<ILaraWays>(static provider => ActivatorUtilities.CreateInstance<LaraWays>(provider, GetWayRefusals(provider)));
        services.TryAddSingleton<ILevelPicks, LevelPicks>();
        services.TryAddSingleton<ILevelModes, LevelModes>();
        services.TryAddSingleton<ILevelColors, LevelViewColors>();
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<OpenLevelInfo>().For(extension.Id)));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelWads>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ITriggerCatalog>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelEventSets>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelSelection>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<ILevelEdits>(extension => ActivatorUtilities.CreateInstance<LevelEdits>(provider, extension)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<ILevelTextures>(extension => ActivatorUtilities.CreateInstance<LevelTexturePixels>(provider, extension)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<IOwnLevelData>(extension => ActivatorUtilities.CreateInstance<OwnLevelDataReader>(provider, extension)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach<ILevelAddedFaces>(extension => ActivatorUtilities.CreateInstance<AddedFacesReader>(provider, extension)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelTools>().For(extension.Id, extension.Name)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(_ => provider.GetRequiredService<LevelMarks>().CreateMarks()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelView>().For(extension.Id)));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelPieces>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelDrops>().For(extension.Id)));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelHistory>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelBuilds>().For(extension.Name, extension.Id)));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<LevelCheckAccess>().For(extension)));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<IEnemyWays>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILaraWays>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelBackups>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelPicks>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelModes>()));
        services.AddSingleton(static provider => ExtensionService.Create(provider.GetRequiredService<ILevelColors>()));

        services.TryAddSingleton(static _ => new ExtensionEnvironment(
            SuiteUserData.TombEditor, "Tomb Editor", SuiteUserData.ExtensionsFolder, SuiteUserData.ExtensionDataFolder, static () => AppLocalization.Instance.LanguageTag)
        {
            SuppliedFolder = SuiteUserData.SuppliedExtensionsFolder,
            ProgramLibrary = typeof(IOpenLevel).Assembly,
            MoreLibraries = [typeof(ExtensionWindow).Assembly],
            LogFile = Logging.LogFileName
        });
        services.TryAddSingleton<IExtensionMessages, EditorExtensionMessages>();
        services.TryAddSingleton<EditorExtensionSettings>();
        services.TryAddSingleton<IExtensionSettings>(static provider => provider.GetRequiredService<EditorExtensionSettings>());
        services.TryAddSingleton<IExtensionWindowSettings>(static provider => provider.GetRequiredService<EditorExtensionSettings>());
        services.TryAddSingleton<IProgramActivity>(static provider => new OpenCommand(
            provider.GetRequiredService<ICurrent<EditorUndoManager>>(), provider.GetRequiredService<DialogHost>, provider.GetRequiredService<LevelEditRefusals>(), provider.GetRequiredService<InteractiveCommandStates>));
        services.AddProgramCommandValues(static provider => ActivatorUtilities.CreateInstance<CommandValues>(provider).GetAll());
        services.AddExtensionHosting();
        services.TryAddSingleton<ExtensionNodeCatalogs>();
        services.AddGameDataForExtensions();

        services.AddExtensionSurfaces();

        return services;
    }

    /// <summary>
    /// Registers what brings the commands of the extensions into the editor: the command host hears of them, and the main window gets their menu and their toolbar buttons. A command gets the
    /// key that its extension would like only when the editor has not given it to a command of its own.
    /// </summary>
    /// <param name="services">The service collection, with the slices of the command host, the surfaces and the key bindings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorExtensionCommands(this IServiceCollection services)
    {
        services.AddExtensionCommands(static provider => [provider.GetRequiredService<TombEditorKeyContributor>()], EditorKeyMap.CanBeCommandKey);
        services.AddExtensionsMenu();
        services.AddExtensionWindows();
        services.AddExtensionPanels();
        services.AddSingleton<ExtensionDock>();
        services.AddSingleton<ExtensionMenuItems>();
        services.AddSingleton<ExtensionToolbarButtons>();
        services.AddSingleton<ExtensionStateNotices>();

        return services;
    }

    // The words for why a question about ways is refused.
    private static Func<string, string> GetWayRefusals(IServiceProvider provider)
    {
        ILocalizationService text = provider.GetService<ILocalizationService>() ?? new LocalizationService();

        return reason => text["~TombEditor.LevelWays." + reason];
    }
}
