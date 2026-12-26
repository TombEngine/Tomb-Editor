#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.LevelStyle;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.Volumes;
using TombEditor.LevelFiles;
using TombEditor.Sessions;
using TombLib.Workbench.Settings;

namespace TombEditor.Composition;

/// <summary>
/// Registers the cores of the commands: what the command groups run for the user and for an agent.
/// </summary>
public static class TombEditorCommandServicesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the cores of the commands, each one per level session but for those of the level files, which replace the level. The command groups live as long as the
    /// program: they take a handle on a core (<see cref="ICurrent{T}"/>) and ask the open session for it when a command runs, so no command keeps the core of a level that closed.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorCommandServices(this IServiceCollection services)
    {
        // The queries.
        services.TryAddScoped<ILevelGuideServices, LevelGuideServices>();
        services.TryAddScoped<ILevelInfoServices, LevelInfoServices>();
        services.TryAddScoped<ILevelStyleServices, LevelStyleServices>();
        services.TryAddScoped<ILightingAssistantServices, LightingAssistantServices>();
        services.TryAddScoped<IPathfindingServices, PathfindingServices>();
        services.TryAddScoped<IPlaceablesServices, PlaceablesServices>();
        services.TryAddScoped<IPlayabilityServices, PlayabilityServices>();
        services.TryAddScoped<ISeamServices, SeamServices>();
        services.TryAddScoped<ISpatialServices, SpatialServices>();
        services.TryAddScoped<ITextViewServices, TextViewServices>();
        services.TryAddScoped<ITexturingAssistantServices, TexturingAssistantServices>();

        // The edits that exist twice: the ones of the user select what they made, the ones of an agent leave the selection of the user alone. Each is registered as itself, never as
        // the interface or the class that both have, so a class gets the ones that it names.
        services.TryAddScoped<AgentObjectServices>();
        services.TryAddScoped<AgentRoomServices>();
        services.TryAddScoped<AgentSectorServices>();
        services.TryAddScoped<UserObjectServices>();
        services.TryAddScoped<UserRoomServices>();
        services.TryAddScoped<UserSectorServices>();

        // The rooms.
        services.TryAddScoped<RoomPropertyServices>();
        services.TryAddScoped<RoomSelectionServices>();
        services.TryAddScoped<RoomShapeServices>();

        // The blocks that a level is built of.
        services.TryAddScoped<IBlueprintServices, BlueprintServices>();
        services.TryAddScoped<DoorBuilding>();
        services.TryAddScoped<FloorBuilding>();
        services.TryAddScoped<RoomConnecting>();

        // The objects of the rooms, and the models that some of them show.
        services.TryAddScoped<ICameraServices, CameraServices>();
        services.TryAddScoped<IFlipMapServices, FlipMapServices>();
        services.TryAddScoped<IImportedGeometryServices, ImportedGeometryServices>();
        services.TryAddScoped<ILightServices, LightServices>();
        services.TryAddScoped<ITriggerServices, TriggerServices>();
        services.TryAddScoped<IVolumeServices, VolumeServices>();
        services.TryAddScoped<ObjectEdits>();
        services.TryAddScoped<ObjectLookup>();
        services.TryAddScoped<ObjectProperties>();
        services.TryAddScoped<SectorObjectSplit>();

        // The textures and the settings of the level.
        services.TryAddScoped<ILevelSetupServices, LevelSetupServices>();
        services.TryAddScoped<IRulesServices, RulesServices>();
        services.TryAddScoped<ITexturingServices, TexturingServices>();

        // The level files: one for the program, because its methods replace the level. A caller that must not write the list of the user registers recent files of its own first.
        services.TryAddSingleton<IRecentLevelFiles>(static provider => new RecentLevelFiles(provider.GetRequiredService<ISettings>()));
        services.TryAddSingleton<LevelFileServices>();
        services.TryAddSingleton<ILevelFileServices>(static provider => provider.GetRequiredService<LevelFileServices>());
        services.TryAddSingleton<LevelFileDialogs>();
        services.TryAddSingleton<DroppedFiles>();

        // The compile and the checks. The compiles are counted, and the log of the last one is kept, for the program and not for one level.
        services.TryAddSingleton<CompileHistory>();
        services.TryAddSingleton<IGameLauncher, GameLauncher>();
        services.TryAddScoped<ILevelBuildServices, LevelBuildServices>();

        // What an agent shows the user, and the picture that an agent looks at. A caller that has no view registers a graphics device source of its own.
        services.TryAddSingleton<IGraphicsDeviceSource, ViewportGraphicsDeviceSource>();
        services.TryAddScoped<ILookServices, LookServices>();
        services.TryAddScoped<INavigationServices, NavigationServices>();

        // What the user sees: one for the program, because it reads the 3D view, which outlives a level, and keeps nothing of a level.
        services.TryAddSingleton<ICurrentViewServices, CurrentViewServices>();

        return services;
    }
}
