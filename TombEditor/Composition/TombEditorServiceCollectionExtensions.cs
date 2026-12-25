#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NLog.Extensions.Logging;
using System;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.AgentSession;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.View;
using TombEditor.Commands.Volumes;
using TombEditor.FileWatching;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Settings;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the language service, the theme and the dialog services), one slice at a time.
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    /// <summary>
    /// Registers the editor accessor and, per slice, one <c>Add...</c> call: the messenger, the notifications and the level session host, the settings, the mode service, the
    /// undo history and the statistics of each level, the autosave, the command host, the command groups, the surfaces, the command palette, the key bindings and the agent bridge.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> to use <see cref="Editor.Instance"/>; a test gives the editor it owns.</param>
    /// <param name="keyBindingsFile">The full path of the file of the keys that the user changed, or <see langword="null"/> for <c>TombEditorKeyBindings.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <param name="paletteRecentsFile">The full path of the file that keeps the commands that the palette ran last, or <see langword="null"/> for <c>TombEditorCommandPaletteRecents.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <param name="agentSettingsFile">The full path of the agent settings file of the suite, or <see langword="null"/> for the file of the user; a test gives a file of its own.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// A slice is one extension method that registers what the slice owns and nothing of another slice, so a test can compose the slices it needs; a slice names the slices it needs in its
    /// documentation. A new slice is added here with one more call.
    /// </para>
    /// <para>
    /// Every registration is lazy: nothing is created until a service is asked for, so batch mode and a second instance, which build the container and never
    /// use the host, create no service of the root (they still load the assemblies of the workbench when this method runs). The container is built before the
    /// <see cref="Editor"/> exists, so the editor comes through the <see cref="EditorAccessor"/>.
    /// </para>
    /// <para>
    /// The editor is never registered, and neither are the narrow interfaces that it implements (<c>TombEditor.Services</c>): a service that the container makes from a
    /// factory belongs to the container, which would dispose the editor with itself, and a contributor that took a view could not be resolved before the editor exists.
    /// A contributor takes the <see cref="EditorAccessor"/> and reads the editor, as the interface it needs, when a command runs.
    /// </para>
    /// <para>
    /// <see cref="AddTombEditorState"/> registers the state that moved out of the editor and the requests to the views. The messenger, the notifications and the level session host (<c>AddTombEditorMessenger</c>, <c>AddTombEditorNotifications</c> and <c>AddLevelSessionServices</c> of
    /// <c>TombEditor.Core</c>) are what the program gives the editor when it creates it; the opener of levels (<c>AddTombEditorDocuments</c>) opens a session for each level, and
    /// the state of a level (the selection, the picks, the level document, the watcher of its files of <see cref="AddTombEditorLevelFileWatcher"/>, the undo history of
    /// <see cref="TombEditorUndoServiceCollectionExtensions.AddTombEditorUndo"/>, the statistics and the lighting of the rooms) is made in the scope of that session, never in the root. The notifications serve the whole program, so the parts of it that tell the user something take them by constructor.
    /// The mode service, the state of the 3D view, the coloring of the sectors and the requests to the 3D view and to the main window (<c>AddTombEditorModes</c>,
    /// <c>AddTombEditorViewport</c>, <see cref="AddTombEditorSectorColoring"/> and <c>AddTombEditorShell</c>) serve the whole program too; the 3D view and the main window
    /// attach themselves to the requests when they are made.
    /// </para>
    /// <para>
    /// The agent bridge (<see cref="TombEditorAgentServiceCollectionExtensions.AddTombEditorAgent"/>) is registered and starts nothing; <see cref="TombEditorAgentStartup.Start"/>, which the program
    /// runs once the main window is up, starts it when the switch of Tomb Editor in the agent settings of the suite says so.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditor(
        this IServiceCollection services,
        Func<Editor?>? getEditor = null,
        string? keyBindingsFile = null,
        string? paletteRecentsFile = null,
        string? agentSettingsFile = null)
    {
        services.AddLogging(static builder => builder.AddNLog());

        services.AddSingleton(getEditor is null ? new EditorAccessor() : new EditorAccessor(getEditor));

        return services
            .AddTombEditorState()
            .AddTombEditorAutoSave()
            .AddTombEditorSettings(resolveTheme: LegacyThemeChoice.Resolve)
            .AddTombEditorCommandHost()
            .AddTombEditorCommandGroups()
            .AddTombEditorSurfaces()
            .AddTombEditorViews()
            .AddTombEditorCommandPalette(paletteRecentsFile ?? TombEditorUserData.PaletteRecentsFile)
            .AddTombEditorKeyBindings(keyBindingsFile ?? TombEditorUserData.KeyBindingsFile)
            .AddTombEditorAgent(AgentInstance.CreateBridgeName(AgentTools.TombEditorId), agentSettingsFile ?? SuiteUserData.AgentSettingsFile);
    }

    /// <summary>
    /// Registers the services that hold the state which moved out of <see cref="Editor"/> and the ones that carry its requests and its events to the views: everything that
    /// <see cref="EditorServices.From"/> reads, and the repair of the selection (<c>AddTombEditorSelectionRepair</c>), the way to rooms and objects
    /// (<c>AddTombEditorRoomNavigation</c>), the level document, the watcher of the level files
    /// (<see cref="AddTombEditorLevelFileWatcher"/>), the undo history
    /// (<see cref="TombEditorUndoServiceCollectionExtensions.AddTombEditorUndo"/>), the statistics (<c>AddTombEditorStatistics</c>) and the lighting of the rooms
    /// (<c>AddTombEditorLighting</c>) of each level session, which the editor resolves in the scope of each session it takes, and the announcer of applied settings
    /// (<c>AddTombEditorSettingsAnnouncer</c>). <see cref="AddTombEditor"/> registers them for
    /// the program, and an editor made without them makes a small container of its own with them.
    /// </summary>
    /// <param name="services">The service collection, with the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorState(this IServiceCollection services)
    {
        // The editor binds itself to the slot of each session it takes, also while no class asks for it.
        services.TryAddScoped<EditorSlot>();

        return services
            .AddTombEditorMessenger()
            .AddTombEditorNotifications()
            .AddLevelSessionServices()
            .AddTombEditorModes()
            .AddTombEditorViewport()
            .AddTombEditorSectorColoring()
            .AddTombEditorShell()
            .AddTombEditorSelectionRepair()
            .AddTombEditorRoomNavigation()
            .AddTombEditorDocuments()
            .AddTombEditorLevelFileWatcher()
            .AddTombEditorUndo()
            .AddTombEditorStatistics()
            .AddTombEditorLighting()
            .AddTombEditorSettingsAnnouncer()
            .AddTombEditorRooms()
            .AddTombEditorSectorEditing()
            .AddTombEditorTriggers()
            .AddTombEditorLights()
            .AddTombEditorObjects()
            .AddTombEditorTexturing()
            .AddTombEditorLevelResources()
            .AddTombEditorInteractiveCommands();
    }

    /// <summary>
    /// Registers the autosave (one for the program, <see cref="LevelAutoSave"/>): its timer outlives a level and saves the level of the current session. Its timer runs on the
    /// UI thread that first resolves it, and it waits for the program to start it or for the level to get unsaved changes.
    /// </summary>
    /// <param name="services">The service collection, with the messenger, the level session host and the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorAutoSave(this IServiceCollection services)
    {
        services.TryAddSingleton<LevelAutoSave>();

        return services;
    }

    /// <summary>
    /// Registers the watcher of the files of a level (<see cref="LevelFileWatcher"/>, one per level session, so it watches the files of its level and ends with it). It passes a
    /// reload to the UI thread through the <c>IUiDispatcher</c> of the container; a container without one (the small container of an editor made without services) reloads on the
    /// thread of the watcher.
    /// </summary>
    /// <param name="services">The service collection, with the messenger, the level session services and the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLevelFileWatcher(this IServiceCollection services)
    {
        services.TryAddScoped<LevelFileWatcher>();

        return services.AddStartedWithLevelSession<LevelFileWatcher>();
    }

    /// <summary>
    /// Registers the coloring of the sectors (one for the program, <see cref="SectorColoringManager"/>): it holds no level data, and its animation runs on a timer of the UI
    /// thread that first resolves it.
    /// </summary>
    /// <param name="services">The service collection, with the messenger and the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorSectorColoring(this IServiceCollection services)
    {
        services.TryAddSingleton<ISectorColoring, SectorColoringManager>();

        return services;
    }

    /// <summary>
    /// Registers the command groups that moved to the suite architecture, each with the services that its commands run on.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// A group declares the commands of the table that it claims, so every entry of the table is in the catalog once, through its group. <see cref="AddTombEditor"/> registers the groups with
    /// the rest of the program, and the command reference for agents (<see cref="TombEditorAgentReference"/>) registers them alone to describe their commands. The
    /// services that reach past the level, the graphics device of the view (<see cref="IGraphicsDeviceSource"/>) and the recent files of the user
    /// (<see cref="IRecentLevelFiles"/>), are registered only when the caller has not registered its own.
    /// </remarks>
    public static IServiceCollection AddTombEditorCommandGroups(this IServiceCollection services)
    {
        // Geometry and Sectors.
        services.AddSingleton<ISectorServices, SectorServices>();
        services.AddCommandGroup<GeometryCommandContributor>();
        services.AddCommandGroup<SectorsCommandContributor>();

        // Rooms.
        services.AddSingleton<IRoomServices, RoomServices>();
        services.AddCommandGroup<RoomsCommandContributor>();

        // Objects.
        services.AddSingleton<IObjectServices, ObjectServices>();
        services.AddCommandGroup<ObjectsCommandContributor>();

        // Clipboard: Cut, Copy and Paste of the Edit menu, over the clipboard of the system.
        services.AddCommandGroup<ClipboardCommandContributor>();

        // Level info: the queries that read the level as a whole and its lists of portals, triggers, lights, volumes, event sets and textures.
        services.AddSingleton<ILevelInfoServices, LevelInfoServices>();
        services.AddCommandGroup<LevelInfoCommandContributor>();

        // Navigation: the focus that moves the selection and the camera of the user to what an agent works on, and the look that draws the level offscreen for an agent. A
        // caller that has no view registers a graphics device source of its own first.
        services.AddSingleton<INavigationServices, NavigationServices>();
        services.TryAddSingleton<IGraphicsDeviceSource, ViewportGraphicsDeviceSource>();
        services.AddSingleton<ILookServices, LookServices>();
        services.AddCommandGroup<NavigationCommandContributor>();

        // View: the camera commands and the drawing and picking options of the 3D view, under their interactive ids.
        services.AddCommandGroup<ViewCommandContributor>();

        // Shell: the tool windows, the layouts, the settings windows and the start of the other programs of the suite, under their interactive ids.
        services.AddCommandGroup<ShellCommandContributor>();

        // Modes: the switches of the mode and of the tool, the highlighted split, the step height and the cancel of the action under way, under their interactive ids.
        services.AddCommandGroup<ModesCommandContributor>();

        // Level files: new, open and save of the level without a dialog. A test registers recent files of its own, so it never writes the list of the user.
        services.TryAddSingleton<IRecentLevelFiles>(static provider => new RecentLevelFiles(provider.GetRequiredService<ISettings>()));
        services.AddSingleton<ILevelFileServices, LevelFileServices>();
        services.AddCommandGroup<LevelFilesCommandContributor>();

        // Level build: the compile of the level without a window, its log, the level checks, and the compile that starts the game. A test registers a launcher that starts nothing.
        services.TryAddSingleton<IGameLauncher, GameLauncher>();
        services.AddSingleton<ILevelBuildServices, LevelBuildServices>();
        services.AddCommandGroup<LevelBuildCommandContributor>();

        // Playability: the level played through from Lara's start, what she reaches and what stays shut.
        services.AddSingleton<IPlayabilityServices, PlayabilityServices>();
        services.AddCommandGroup<PlayabilityCommandContributor>();

        // Space: the queries that read the level as space for Lara (a point, a sector, room connections, routes, jumps and lines of sight).
        services.AddSingleton<ISpatialServices, SpatialServices>();
        services.AddCommandGroup<SpatialCommandContributor>();

        // Rules: the movement limits of Lara and the limits of the engine that the level is built against, and the edits of the movement limits.
        services.AddSingleton<IRulesServices, RulesServices>();
        services.AddCommandGroup<RulesCommandContributor>();

        // Level guide: the guide for agents on building spaces that Lara can use and on lighting them, with the movement limits of the level filled in.
        services.AddSingleton<ILevelGuideServices, LevelGuideServices>();
        services.AddCommandGroup<LevelGuideCommandContributor>();

        // Seams: the query that checks the room geometry for T-junctions, where vertex lighting jumps and cracks can show.
        services.AddSingleton<ISeamServices, SeamServices>();
        services.AddCommandGroup<SeamCommandContributor>();

        // Text views: the queries that draw a room as text, a top-down map and a side section.
        services.AddSingleton<ITextViewServices, TextViewServices>();
        services.AddCommandGroup<TextViewCommandContributor>();

        // Pathfinding: the queries that read the enemy pathfinding data of the level without a compile, kept until the level changes.
        services.AddSingleton<IPathfindingServices, PathfindingServices>();
        services.AddCommandGroup<PathfindingCommandContributor>();

        // Blueprints: a room built or reshaped from the grids of a text map.
        services.AddSingleton<IBlueprintServices, BlueprintServices>();
        services.AddCommandGroup<BlueprintCommandContributor>();

        // Texturing: the pictures of texture tiles, the texturing of faces and the level textures and animated texture sets.
        services.AddSingleton<ITexturingServices, TexturingServices>();
        services.AddCommandGroup<TexturingCommandContributor>();

        // Texturing assistant: the tile analysis of texture pages and the consistency check of the texturing of rooms, which reports and suggests and changes nothing.
        services.AddSingleton<ITexturingAssistantServices, TexturingAssistantServices>();
        services.AddCommandGroup<TexturingAssistantCommandContributor>();

        // Lights: the edits of lights, of the ambient light and the sun of rooms, and the relight.
        services.AddSingleton<ILightServices, LightServices>();
        services.AddCommandGroup<LightsCommandContributor>();

        // Lighting assistant: the estimated light of rooms and the rooms that are too dark or flat.
        services.AddSingleton<ILightingAssistantServices, LightingAssistantServices>();
        services.AddCommandGroup<LightingAssistantCommandContributor>();

        // Placeables: what the loaded wads offer to place, with the categories of the catalogs.
        services.AddSingleton<IPlaceablesServices, PlaceablesServices>();
        services.AddCommandGroup<PlaceablesCommandContributor>();

        // Triggers: the trigger types and parameters that the game version offers, and the triggers that are added and changed.
        services.AddSingleton<ITriggerServices, TriggerServices>();
        services.AddCommandGroup<TriggersCommandContributor>();

        // Volumes: the volumes and the event sets of a Tomb Engine level.
        services.AddSingleton<IVolumeServices, VolumeServices>();
        services.AddCommandGroup<VolumesCommandContributor>();

        // Flip maps: the flip groups, their room pairs and the triggers that turn them on and off.
        services.AddSingleton<IFlipMapServices, FlipMapServices>();
        services.AddCommandGroup<FlipMapsCommandContributor>();

        // Cameras: the cameras, the flyby cameras and their sequences, and the sinks.
        services.AddSingleton<ICameraServices, CameraServices>();
        services.AddCommandGroup<CamerasCommandContributor>();

        // Imported geometry: the models of the level and the objects that place them.
        services.AddSingleton<IImportedGeometryServices, ImportedGeometryServices>();
        services.AddCommandGroup<ImportedGeometryCommandContributor>();

        // Level setup: the game version, paths and options of the level, and its wads and sound catalogs.
        services.AddSingleton<ILevelSetupServices, LevelSetupServices>();
        services.AddCommandGroup<LevelSetupCommandContributor>();

        // Building blocks: corridors, portals between rooms, doors with their triggers, stairs, slopes, pits and ledges, each one undo step.
        services.AddSingleton<IBuildingServices, BuildingServices>();
        services.AddCommandGroup<BuildingCommandContributor>();

        // Agent session: what agents changed in this session, step by step, from the journal that the agent registrations keep.
        services.AddSingleton<IAgentSessionServices, AgentSessionServices>();
        services.AddCommandGroup<AgentSessionCommandContributor>();

        return services;
    }
}
