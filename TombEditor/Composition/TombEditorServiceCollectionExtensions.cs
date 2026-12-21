#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.QuickPick.Commands;
using NLog;
using NLog.Extensions.Logging;
using System;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.AgentSession;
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
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.Volumes;
using TombEditor.Features.CommandPalette;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.AgentBridge.Instances;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.DependencyInjection;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the theme and the dialog services).
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Registers the editor accessor, the messenger and the level session host, the focus probe of the key bindings, the command host of the workbench, the legacy commands, the key bindings
    /// and the command palette of the editor.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="getEditor">Returns the editor, or <see langword="null"/> to use <see cref="Editor.Instance"/>; a test gives the editor it owns.</param>
    /// <param name="keyBindingsFile">The full path of the file of the keys that the user changed, or <see langword="null"/> for <c>TombEditorKeyBindings.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <param name="paletteRecentsFile">The full path of the file that keeps the commands that the palette ran last, or <see langword="null"/> for <c>TombEditorCommandPaletteRecents.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <param name="agentSettingsFile">The full path of the agent settings file of the suite, or <see langword="null"/> for the file of the user; a test gives a file of its own.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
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
    /// The messenger, the notifications and the level session host (<c>AddTombEditorMessenger</c>, <c>AddTombEditorNotifications</c> and <c>AddLevelSessionServices</c> of
    /// <c>TombEditor.Core</c>) are what the program gives the editor when it creates it; the editor opens a session for each level, and the state of a level (the sector selection) is
    /// made in the scope of that session, never in the root. The notifications serve the whole program, so the parts of it that tell the user something take them by constructor.
    /// </para>
    /// <para>
    /// The focus probe is registered before <c>AddWorkbenchWpf</c>, which keeps what is there (see <see cref="TombEditorEditingFocus"/>). Every command is declared Global (see
    /// <see cref="TombEditorKeyContributor"/>), so the probe serves the text rule of the key gate and the commands that are migrated later.
    /// </para>
    /// <para>
    /// The key bindings are declared (<see cref="TombEditorKeyContributor"/>) and loaded on demand. <see cref="TombEditorKeys.StartAsync"/>, which the main window calls, loads them, attaches the
    /// router (the only path of a key) and starts the shortcut texts (<see cref="ShortcutTexts"/>), the keys of the split highlight (<see cref="SplitHighlightKeys"/>) and the reporter of the commands
    /// that fail (<see cref="CommandFailureReporter"/>). The commands of the host (<see cref="LegacyCommandContributor"/>) are what the menu, the toolbar, the view models and the context menus run (<see cref="EditorSurfaceBindings"/>,
    /// <see cref="HostedCommands"/>); the rules of their state are <see cref="LegacyCommandStates"/>, and <see cref="CommandStateRelay"/> tells the surfaces when to ask them again.
    /// <see cref="TombEditorUndoContributor"/> gives the host <c>edit.undo</c> and <c>edit.redo</c> over the history of the editor (the legacy <c>Undo</c> and <c>Redo</c> play the same history), and makes
    /// every command run of the host one undo step. The keys that the user saved in the XML configuration reach the file of the key bindings through <c>HotkeyMigrationStartup</c>, which the program runs at its start.
    /// </para>
    /// <para>
    /// The command palette (<see cref="CommandPaletteLauncher"/>) lists the legacy commands (<see cref="CommandPaletteRows"/>). It is opened by the legacy command <c>ShowCommandPalette</c>, which has its key like every other command, so the
    /// palette commands of the workbench (<c>palette.commands</c> and its kind) are not registered: their default keys, such as Ctrl+T, belong to commands of the editor. The editor has no files mode, so
    /// a text with no prefix lists the commands too (one mode, one list of recent commands), and the commands that were run last are kept between runs in a file beside the other files of the user.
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

        // The messenger, the notifications and the level session host, which the editor takes when the program creates it, and the state of a level, which each session makes for itself.
        services.AddTombEditorMessenger();
        services.AddTombEditorNotifications();
        services.AddLevelSessionServices();

        // The settings of the editor, app-wide; the program registers the host that it started before it built the container, so this adds only what is missing.
        services.AddTombEditorSettings(resolveTheme: LegacyThemeChoice.Resolve);

        services.AddSingleton<IEditorFocusProbe, TombEditorEditingFocus>();
        services.AddWorkbenchWpf();
        services.AddWorkbenchCommands(CreateHostOptions);
        services.AddCommandContributor<LegacyCommandContributor>();
        services.AddCommandContributor<TombEditorUndoContributor>();

        services.AddTombEditorCommandGroups();

        // The backup of the level when an agent session starts.
        services.AddSingleton(static provider => new LevelAgentBackup(provider.GetRequiredService<EditorAccessor>(), LevelAgentBackup.CreateBackups()));

        // The surfaces: what the menu items and the buttons run, the rules of their state, and the notices that tell them to ask the rules again. A test registers a clipboard of its own first.
        services.TryAddSingleton<IClipboardQuery, ClipboardQuery>();
        services.AddSingleton<LegacyCommandStates>();
        services.AddSingleton(static provider => new HostCommands(provider.GetRequiredService<CommandHost>()));
        services.AddSingleton(static provider => new CommandStateRelay(provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<LegacyCommandStates>(), provider.GetService<IUiDispatcher>()));
        services.AddSingleton<EditorSurfaceBindings>();

        // The command palette: the legacy commands in a popup of the main window, opened by the command ShowCommandPalette. Only the palette host is registered, not the palette commands of the workbench,
        // whose default keys (Ctrl+T among them) belong to commands of the editor.
        services.AddSingleton<CommandPaletteRows>();
        services.AddPaletteHost(provider => CreatePaletteOptions(provider, paletteRecentsFile ?? TombEditorUserData.PaletteRecentsFile));
        services.AddSingleton(static provider =>
        {
            // The palette shows the key that each command has now, which follows a rebinding.
            var host = provider.GetRequiredService<PaletteHost>();
            var shortcuts = provider.GetRequiredService<ShortcutTexts>();

            host.GetShortcutText = id => shortcuts[id];

            return new CommandPaletteLauncher(host);
        });

        // Tomb Editor can run several instances on one configuration: the store takes the turn on the file for a save and merges with what the file holds then, so a rebinding in one
        // instance is not taken back by another. It is registered by itself because the start of the shortcuts reads why a file was refused from it.
        string overridesFile = keyBindingsFile ?? TombEditorUserData.KeyBindingsFile;

        services.AddSingleton<SharedKeyBindingOverrideStore>(provider => new TombEditorKeyBindingOverrideStore(overridesFile, provider.GetService<ILoggerFactory>()?.CreateLogger("TombEditor.KeyBindings")));
        services.AddWorkbenchKeyBindings(overridesFile, static provider => provider.GetRequiredService<SharedKeyBindingOverrideStore>());
        services.AddKeyBindingContributor<TombEditorKeyContributor>();
        services.AddSingleton<ShortcutTexts>();
        services.AddSingleton<SplitHighlightKeys>();
        services.AddSingleton(static provider => new CommandFailureReporter(provider.GetRequiredService<CommandHost>(), provider.GetRequiredService<IMessageService>(), "Tomb Editor"));

        services.AddTombEditorAgent(AgentInstance.CreateBridgeName(AgentTools.TombEditorId), agentSettingsFile ?? SuiteUserData.AgentSettingsFile);

        return services;
    }

    /// <summary>
    /// Registers the command groups that moved to the suite architecture, each with the services that its commands run on.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// A group declares the legacy ids of its commands itself, and the legacy contributor leaves those ids out. <see cref="AddTombEditor"/> registers the groups with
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

        // Level info: the queries that read the level as a whole and its lists of portals, triggers, lights, volumes, event sets and textures.
        services.AddSingleton<ILevelInfoServices, LevelInfoServices>();
        services.AddCommandGroup<LevelInfoCommandContributor>();

        // Navigation: the focus that moves the selection and the camera of the user to what an agent works on, and the look that draws the level offscreen for an agent. A
        // caller that has no view registers a graphics device source of its own first.
        services.AddSingleton<INavigationServices, NavigationServices>();
        services.TryAddSingleton<IGraphicsDeviceSource, ViewportGraphicsDeviceSource>();
        services.AddSingleton<ILookServices, LookServices>();
        services.AddCommandGroup<NavigationCommandContributor>();

        // Level files: new, open and save of the level without a dialog. A test registers recent files of its own, so it never writes the list of the user.
        services.TryAddSingleton<IRecentLevelFiles>(static _ => RecentLevelFiles.User);
        services.AddSingleton<ILevelFileServices, LevelFileServices>();
        services.AddCommandGroup<LevelFilesCommandContributor>();

        // Level build: the compile of the level without a window, its log, and the level checks.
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

    private static PaletteHostOptions CreatePaletteOptions(IServiceProvider provider, string recentsFile)
    {
        var text = provider.GetRequiredService<ILocalizationService>();

        var commands = CommandQuickPickOptions.Default with
        {
            Name = text["~TombEditor.CommandPalette.Name"],
            Placeholder = text["~TombEditor.CommandPalette.Placeholder"],
            EmptyText = text["~TombEditor.CommandPalette.Empty"],
            RecentGroupLabel = text["~TombEditor.CommandPalette.Recent"],
            OtherGroupLabel = text["~TombEditor.CommandPalette.Other"]
        };

        return new PaletteHostOptions
        {
            RefineCommandItem = provider.GetRequiredService<CommandPaletteRows>().Refine,
            RecentsPath = recentsFile,
            Commands = commands,
            CommandsWithoutPrefix = true
        };
    }

    private static CommandHostOptions CreateHostOptions(IServiceProvider provider)
        => new()
        {
            Dispatcher = provider.GetService<IUiDispatcher>(),
            ReportFault = static exception => s_logger.Error(exception, "A command or a surface of Tomb Editor failed.")
        };
}
