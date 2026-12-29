#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NLog.Extensions.Logging;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.View;
using TombEditor.Commands.Volumes;
using TombEditor.FileWatching;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;

namespace TombEditor.Composition;

/// <summary>
/// The composition root of Tomb Editor: what the program needs besides what <c>WPFInitializer</c> registers (WPF, the language service, the theme and the dialog services), one slice at a time.
/// </summary>
public static class TombEditorServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services of the program, per slice with one <c>Add...</c> call: the messenger, the notifications and the level session host, the settings, the mode service, the
    /// undo history and the statistics of each level, the autosave, the command host, the command groups, the surfaces, the command palette, the key bindings and the
    /// commands of the extensions.
    /// </summary>
    /// <param name="services">The service collection, as <c>WPFInitializer.InitializeWPF</c> made it.</param>
    /// <param name="keyBindingsFile">The full path of the file of the keys that the user changed, or <see langword="null"/> for <c>TombEditorKeyBindings.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <param name="paletteRecentsFile">The full path of the file that keeps the commands that the palette ran last, or <see langword="null"/> for <c>TombEditorCommandPaletteRecents.json</c> beside the configuration; a test gives a file of its own.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// A slice is one extension method that registers what the slice owns and nothing of another slice, so a test can compose the slices it needs; a slice names the slices it needs in its
    /// documentation. A new slice is added here with one more call.
    /// </para>
    /// <para>
    /// Every registration is lazy: nothing is created until a service is asked for, so batch mode and a second instance, which build the container and never
    /// use the host, create no service of the root (they still load the assemblies of the workbench when this method runs). The container is built before a level
    /// is open; <see cref="EditorStart"/> opens the first one.
    /// </para>
    /// <para>
    /// A contributor of commands lives as long as the program, so it takes a handle on the services of the open level (<see cref="ICurrent{T}"/>), which it asks when a command
    /// runs, and the <see cref="InteractiveCommandRunner"/> for the commands of the menus.
    /// </para>
    /// <para>
    /// <see cref="AddTombEditorState"/> registers the state of the program and of its levels and the requests to the views. The messenger, the notifications and the level session host (<c>AddTombEditorMessenger</c>, <c>AddTombEditorNotifications</c> and <c>AddLevelSessionServices</c> of
    /// <c>TombEditor.Core</c>) serve the whole program; the opener of levels (<c>AddTombEditorDocuments</c>) opens a session for each level, and
    /// the state of a level (the selection, the picks, the level document, the watcher of its files of <see cref="AddTombEditorLevelFileWatcher"/>, the undo history of
    /// <see cref="TombEditorUndoServiceCollectionExtensions.AddTombEditorUndo"/>, the statistics and the lighting of the rooms) is made in the scope of that session, never in the root. The notifications serve the whole program, so the parts of it that tell the user something take them by constructor.
    /// The mode service, the state of the 3D view, the coloring of the sectors and the requests to the 3D view and to the main window (<c>AddTombEditorModes</c>,
    /// <c>AddTombEditorViewport</c>, <see cref="AddTombEditorSectorColoring"/> and <c>AddTombEditorShell</c>) serve the whole program too; the 3D view and the main window
    /// attach themselves to the requests when they are made.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddTombEditor(
        this IServiceCollection services,
        string? keyBindingsFile = null,
        string? paletteRecentsFile = null)
    {
        services.AddLogging(static builder => builder.AddNLog());

        return services
            .AddTombEditorState()
            .AddTombEditorAutoSave()
            .AddTombEditorSettings(resolveTheme: LegacyThemeChoice.Resolve)
            .AddTombEditorCommandHost()
            .AddTombEditorCommandGroups()
            .AddTombEditorSurfaces()
            .AddTombEditorCommandPalette(paletteRecentsFile ?? TombEditorUserData.PaletteRecentsFile)
            .AddTombEditorKeyBindings(keyBindingsFile ?? TombEditorUserData.KeyBindingsFile)
            .AddTombEditorExtensionCommands();
    }

    /// <summary>
    /// Registers the state of the program and of its levels, what changes it, and what carries requests and messages to the views: the messenger, the notifications, the mode, the state of
    /// the 3D view and the requests to the views of the program; the repair of the selection (<c>AddTombEditorSelectionRepair</c>), the way to rooms and objects
    /// (<c>AddTombEditorRoomNavigation</c>), the level document, the watcher of the level files
    /// (<see cref="AddTombEditorLevelFileWatcher"/>), the undo history
    /// (<see cref="TombEditorUndoServiceCollectionExtensions.AddTombEditorUndo"/>), the statistics (<c>AddTombEditorStatistics</c>), the list of the problems
    /// (<c>AddTombEditorLevelProblems</c>), the lighting of the rooms
    /// (<c>AddTombEditorLighting</c>) and the fog of its script (<c>AddTombEditorLevelFog</c>) of each level session, the announcer of applied settings (<c>AddTombEditorSettingsAnnouncer</c>) and the host of the extensions
    /// (<see cref="TombEditorExtensionsServiceCollectionExtensions.AddTombEditorExtensions"/>). <see cref="AddTombEditor"/> registers them
    /// for the program; a test that needs no command host is content with them.
    /// </summary>
    /// <param name="services">The service collection, with the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorState(this IServiceCollection services)
        => services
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
            .AddTombEditorEnemyReach()
            .AddTombEditorLevelProblems()
            .AddTombEditorLighting()
            .AddTombEditorLevelFog()
            .AddTombEditorSettingsAnnouncer()
            .AddTombEditorExtensions()
            .AddTombEditorRooms()
            .AddTombEditorSectorEditing()
            .AddTombEditorTriggers()
            .AddTombEditorLights()
            .AddTombEditorObjects()
            .AddTombEditorTexturing()
            .AddTombEditorLevelResources()
            .AddTombEditorCommandServices()
            .AddTombEditorInteractiveCommands()
            .AddTombEditorDockPanels()
            .AddTombEditorWindows();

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
    /// reload to the UI thread through the <c>IUiDispatcher</c> of the container; a container without one (which a test can build) reloads on the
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
    /// Registers the command groups that moved to the suite architecture. The services that their commands run on belong to a level session
    /// (<see cref="TombEditorCommandServicesServiceCollectionExtensions.AddTombEditorCommandServices"/>), and a group asks the open session for them when a command runs.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// A group declares the commands of the table that it claims, so every entry of the table is in the catalog once, through its group. <see cref="AddTombEditor"/> registers the groups with
    /// the rest of the program.
    /// </remarks>
    public static IServiceCollection AddTombEditorCommandGroups(this IServiceCollection services)
    {
        // Geometry and Sectors.
        services.AddCommandGroup<GeometryCommandContributor>();
        services.AddCommandGroup<SectorsCommandContributor>();

        // Rooms.
        services.AddCommandGroup<RoomsCommandContributor>();

        // Objects.
        services.AddCommandGroup<ObjectsCommandContributor>();

        // Clipboard: Cut, Copy and the pastes of the Edit menu, over the clipboard of the system.
        services.AddCommandGroup<ClipboardCommandContributor>();

        // Navigation: the search and the widening of a half selection.
        services.AddCommandGroup<NavigationCommandContributor>();

        // View: the camera commands and the drawing and picking options of the 3D view.
        services.AddCommandGroup<ViewCommandContributor>();

        // Shell: the tool windows, the layouts, the settings windows and the start of the other programs of the suite.
        services.AddCommandGroup<ShellCommandContributor>();

        // Modes: the switches of the mode and of the tool, the highlighted split, the step height and the cancel of the action under way.
        services.AddCommandGroup<ModesCommandContributor>();

        // Level files: new, open, import and save, and the exports of the File menu.
        services.AddCommandGroup<LevelFilesCommandContributor>();

        // Level build: the compile of the level, and the compile that starts the game.
        services.AddCommandGroup<LevelBuildCommandContributor>();

        // Texturing: the textures of the selected faces and the level textures.
        services.AddCommandGroup<TexturingCommandContributor>();

        // Lights: the placement of lights and the ambient light of a room.
        services.AddCommandGroup<LightsCommandContributor>();

        // Volumes: the event sets of the volumes and the global event sets.
        services.AddCommandGroup<VolumesCommandContributor>();

        // Level setup: the wads and the sound catalogs of the level.
        services.AddCommandGroup<LevelSetupCommandContributor>();

        return services;
    }
}
