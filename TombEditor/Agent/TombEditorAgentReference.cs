#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.Volumes;
using TombEditor.Composition;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Reference;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Agent;

/// <summary>
/// The command reference of Tomb Editor for agents (<c>docs/agents/tombeditor-commands.md</c>): the commands that an agent can reach, with the English texts, from a catalog
/// that is composed without the window, the editor or a graphics device, so it is made wherever .NET runs.
/// </summary>
/// <remarks>
/// <para>
/// The catalog holds the command groups and the history of <see cref="TombEditorServiceCollectionExtensions.AddTombEditor"/>, which declare every command that
/// <see cref="TombEditorAgentRules"/> lists; the legacy commands of the menus, the keys and the palette are left out, because an agent never reaches them. No command of
/// it runs: the editor is missing, and the services that only a run reads refuse every call (<see cref="DescribeOnlyService"/>).
/// </para>
/// <para>
/// A command group that <c>AddTombEditor</c> gains is registered here as well. A listed command that the catalog lacks fails <see cref="Create"/>, and a test compares this
/// catalog with the one of the program.
/// </para>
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

    // The container of the catalog: the command host, the history and the command groups with their services, over an editor that does not exist.
    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ILocalizationService>(new LocalizationService(AppLocalization.CreateEnglish()));
        services.AddSingleton(new EditorAccessor(static () => null));
        services.AddSingleton(DescribeOnlyService.For<IClipboardQuery>());
        services.AddSingleton<LegacyCommandStates>();
        services.AddWorkbenchCommands();
        services.AddCommandContributor<TombEditorUndoContributor>();

        // The command groups and their services, as AddTombEditor registers them. The services that reach past the level (the recent files of the user and the
        // graphics device of the view) refuse every call.
        services.AddSingleton<ISectorServices, SectorServices>();
        services.AddCommandGroup<GeometryCommandContributor>();
        services.AddCommandGroup<SectorsCommandContributor>();
        services.AddSingleton<IRoomServices, RoomServices>();
        services.AddCommandGroup<RoomsCommandContributor>();
        services.AddSingleton<IObjectServices, ObjectServices>();
        services.AddCommandGroup<ObjectsCommandContributor>();
        services.AddSingleton<ILevelInfoServices, LevelInfoServices>();
        services.AddCommandGroup<LevelInfoCommandContributor>();
        services.AddSingleton<INavigationServices, NavigationServices>();
        services.AddSingleton(DescribeOnlyService.For<IGraphicsDeviceSource>());
        services.AddSingleton<ILookServices, LookServices>();
        services.AddCommandGroup<NavigationCommandContributor>();
        services.AddSingleton(DescribeOnlyService.For<IRecentLevelFiles>());
        services.AddSingleton<ILevelFileServices, LevelFileServices>();
        services.AddCommandGroup<LevelFilesCommandContributor>();
        services.AddSingleton<ILevelBuildServices, LevelBuildServices>();
        services.AddCommandGroup<LevelBuildCommandContributor>();
        services.AddSingleton<ISpatialServices, SpatialServices>();
        services.AddCommandGroup<SpatialCommandContributor>();
        services.AddSingleton<IRulesServices, RulesServices>();
        services.AddCommandGroup<RulesCommandContributor>();
        services.AddSingleton<ISeamServices, SeamServices>();
        services.AddCommandGroup<SeamCommandContributor>();
        services.AddSingleton<ITextViewServices, TextViewServices>();
        services.AddCommandGroup<TextViewCommandContributor>();
        services.AddSingleton<IBlueprintServices, BlueprintServices>();
        services.AddCommandGroup<BlueprintCommandContributor>();
        services.AddSingleton<ITexturingServices, TexturingServices>();
        services.AddCommandGroup<TexturingCommandContributor>();
        services.AddSingleton<ITexturingAssistantServices, TexturingAssistantServices>();
        services.AddCommandGroup<TexturingAssistantCommandContributor>();
        services.AddSingleton<ILightServices, LightServices>();
        services.AddCommandGroup<LightsCommandContributor>();
        services.AddSingleton<ILightingAssistantServices, LightingAssistantServices>();
        services.AddCommandGroup<LightingAssistantCommandContributor>();
        services.AddSingleton<IPlaceablesServices, PlaceablesServices>();
        services.AddCommandGroup<PlaceablesCommandContributor>();
        services.AddSingleton<ITriggerServices, TriggerServices>();
        services.AddCommandGroup<TriggersCommandContributor>();
        services.AddSingleton<IVolumeServices, VolumeServices>();
        services.AddCommandGroup<VolumesCommandContributor>();
        services.AddSingleton<IFlipMapServices, FlipMapServices>();
        services.AddCommandGroup<FlipMapsCommandContributor>();
        services.AddSingleton<ICameraServices, CameraServices>();
        services.AddCommandGroup<CamerasCommandContributor>();
        services.AddSingleton<IImportedGeometryServices, ImportedGeometryServices>();
        services.AddCommandGroup<ImportedGeometryCommandContributor>();
        services.AddSingleton<ILevelSetupServices, LevelSetupServices>();
        services.AddCommandGroup<LevelSetupCommandContributor>();
        services.AddSingleton<IBuildingServices, BuildingServices>();
        services.AddCommandGroup<BuildingCommandContributor>();

        return services;
    }
}
