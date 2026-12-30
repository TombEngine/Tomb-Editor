using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.LevelProblems;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Pathfinding;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Workbench.DependencyInjection;

namespace TombEditor.Composition;

/// <summary>
/// Registers the parts of Tomb Editor that need no user interface: the messenger, the services of the whole program, and the level session with the state that belongs to it.
/// </summary>
/// <remarks>
/// Every registration uses TryAdd, so a caller (a test) can register its own first. The state of a level is scoped: it is resolved from <see cref="LevelSession.Services"/>, never from
/// the root, so build the provider with scope validation in debug builds and tests.
/// </remarks>
public static class TombEditorCoreServiceCollectionExtensions
{
    /// <summary>
    /// Registers the messenger of the program: one strong-reference messenger for the whole run, through which the services announce what changed. Nobody uses the static default of
    /// the toolkit. A recipient registers in its constructor and unregisters when it ends, because a strong messenger keeps it alive until then.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorMessenger(this IServiceCollection services)
    {
        services.TryAddSingleton<IMessenger>(static _ => new StrongReferenceMessenger());

        return services;
    }

    /// <summary>
    /// Registers the notifications (one for the program): the messages for the user belong to no level, and the parts of the program that post them outlive a level or run before
    /// the first one. They are announced on the UI thread when the container has an <see cref="IUiDispatcher"/>.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorNotifications(this IServiceCollection services)
    {
        services.TryAddSingleton<INotificationService, NotificationService>();

        return services;
    }

    /// <summary>
    /// Registers the mode and tool service (one for the program): how the user works belongs to no level, so the mode and the tool stay when another level is opened. The code
    /// that replaces the level ends the action under way first.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the notifications and the level session host of <see cref="AddTombEditorMessenger"/>,
    /// <see cref="AddTombEditorNotifications"/> and <see cref="AddLevelSessionServices"/>, and the settings (<see cref="AddTombEditorSettings"/>, or settings of the caller).
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorModes(this IServiceCollection services)
    {
        services.TryAddSingleton<IModeService, ModeService>();

        return services;
    }

    /// <summary>
    /// Registers the state of the 3D view and the requests to it (one each for the program): the view outlives a level, and it leaves the fly mode and the preview itself when
    /// another level is opened. The view attaches itself to <see cref="CameraRequests"/>, which is also registered as <see cref="ICameraRequests"/>.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorViewport(this IServiceCollection services)
    {
        services.TryAddSingleton<IViewportService, ViewportService>();
        services.TryAddSingleton<CameraRequests>();
        services.TryAddSingleton<ICameraRequests>(static provider => provider.GetRequiredService<CameraRequests>());

        return services;
    }

    /// <summary>
    /// Registers the requests to the main window (one for the program). The window attaches itself to <see cref="ShellCommands"/>, which is also registered as
    /// <see cref="IShellCommands"/>.
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorShell(this IServiceCollection services)
    {
        services.TryAddSingleton<ShellCommands>();
        services.TryAddSingleton<IShellCommands>(static provider => provider.GetRequiredService<ShellCommands>());

        return services;
    }

    /// <summary>
    /// Registers the level session host (one for the program) and the services that hold the state of one level (one per session): the session itself, which the services of the
    /// session take for its level, the selection and the picks, which announce what is no longer selected and picked when another level replaces the open one. Code that lives as long
    /// as the program takes a handle on a service of the open session (<see cref="ICurrent{T}"/>).
    /// </summary>
    /// <param name="services">The service collection, with the messenger of <see cref="AddTombEditorMessenger"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddLevelSessionServices(this IServiceCollection services)
    {
        services.TryAddSingleton<ILevelSessionHost, LevelSessionHost>();
        services.TryAddSingleton(typeof(ICurrent<>), typeof(CurrentSessionService<>));
        services.AddSessionSlot<LevelSession>();
        services.TryAddScoped<ISelectionService, SelectionService>();
        services.TryAddScoped<IPickService, PickService>();

        return services.AddLevelSessionHandover<SelectionHandover>().AddLevelSessionHandover<PicksHandover>();
    }

    /// <summary>
    /// Registers the repair of the selection of a level (<see cref="SelectionRepair"/>, one per level session): it follows the changes of the level of its session, so it
    /// starts with the session.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services and the requests to the 3D view of <see cref="AddTombEditorMessenger"/>,
    /// <see cref="AddLevelSessionServices"/> and <see cref="AddTombEditorViewport"/>.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorSelectionRepair(this IServiceCollection services)
    {
        services.TryAddScoped<SelectionRepair>();

        return services.AddStartedWithLevelSession<SelectionRepair>();
    }

    /// <summary>
    /// Registers the way to the rooms and objects of a level (<see cref="RoomNavigation"/>, one per level session): it selects them and frames them with the camera.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services and the requests to the 3D view of <see cref="AddTombEditorMessenger"/>,
    /// <see cref="AddLevelSessionServices"/> and <see cref="AddTombEditorViewport"/>, and the settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorRoomNavigation(this IServiceCollection services)
    {
        services.TryAddScoped<RoomNavigation>();

        return services;
    }

    /// <summary>
    /// Registers the level document: the opener of levels (one for the program, <see cref="ILevelOpener"/>), which every path that replaces the level takes, and the document of
    /// each level (one per level session, <see cref="ILevelDocument"/>), which holds whether the level has unsaved changes and applies new level settings.
    /// The notes of what happened to each level (<see cref="LevelHistoryLog"/>) are beside it.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services, the mode service, the requests to the 3D view and the lighting of
    /// <see cref="AddTombEditorMessenger"/>, <see cref="AddLevelSessionServices"/>, <see cref="AddTombEditorModes"/>, <see cref="AddTombEditorViewport"/> and
    /// <see cref="AddTombEditorLighting"/>, and the settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorDocuments(this IServiceCollection services)
    {
        services.TryAddSingleton<ILevelOpener, LevelOpener>();
        services.TryAddScoped<ILevelDocument, LevelDocument>();
        services.TryAddSingleton<LevelIds>();
        services.TryAddScoped<LevelHistoryLog>();

        return services;
    }

    /// <summary>
    /// Registers the statistics of a level (<see cref="ILevelStatistics"/>, one per level session): they count the level of the session, and what the last compile made
    /// belongs to that level, so a new level starts uncounted and uncompiled.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger and the level session services of <see cref="AddTombEditorMessenger"/> and <see cref="AddLevelSessionServices"/>, and the
    /// settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorStatistics(this IServiceCollection services)
    {
        services.TryAddScoped<ILevelStatistics, LevelStatisticsService>();

        return services.AddStartedWithLevelSession<ILevelStatistics>();
    }

    /// <summary>
    /// Registers the picture of where the enemies of a level can get to (<see cref="IEnemyReachService"/>) and the boxes that it is made from (<see cref="PathfindingBoxes"/>), one of each per level session. The picture follows
    /// the selection and the changes of the level of its session.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger and the level session services of <see cref="AddTombEditorMessenger"/> and <see cref="AddLevelSessionServices"/>, the state of the 3D view and the
    /// settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorEnemyReach(this IServiceCollection services)
    {
        services.TryAddScoped<PathfindingBoxes>();
        services.TryAddScoped<IEnemyReachService, EnemyReachService>();

        return services.AddStartedWithLevelSession<IEnemyReachService>();
    }

    /// <summary>
    /// Registers the list of the problems of a level (<see cref="ILevelProblemList"/>) and the way to their places (<see cref="LevelProblemNavigation"/>), one of each per level session, so a new level starts
    /// unchecked. The list runs the checks of every registered <see cref="ILevelCheckSource"/>; this registers the one of the program, with every registered <see cref="ILevelCheck"/>, all of <see cref="LevelChecks.All"/> among them.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services and the documents of <see cref="AddTombEditorMessenger"/>, <see cref="AddLevelSessionServices"/> and
    /// <see cref="AddTombEditorDocuments"/>, and the way to the rooms (<see cref="AddTombEditorRoomNavigation"/>).
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLevelProblems(this IServiceCollection services)
    {
        foreach (ILevelCheck check in LevelChecks.All)
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(ILevelCheck), check));

        services.TryAddEnumerable(ServiceDescriptor.Scoped<ILevelCheckSource, ProgramCheckSource>());
        services.TryAddScoped<ILevelProblemList, LevelProblemList>();
        services.TryAddScoped<LevelProblemNavigation>();

        return services;
    }

    /// <summary>
    /// Registers the lighting of the rooms of a level (<see cref="ILevelLighting"/>, one per level session): it lights the rooms of the level of its session, and the quality of
    /// the light preview that they were last lit at belongs to that level.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services and the mode service of <see cref="AddTombEditorMessenger"/>, <see cref="AddLevelSessionServices"/>
    /// and <see cref="AddTombEditorModes"/>, and the settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLighting(this IServiceCollection services)
    {
        services.TryAddScoped<ILevelLighting, LevelLightingService>();

        return services.AddStartedWithLevelSession<ILevelLighting>();
    }

    /// <summary>
    /// Registers the reading of the fog of a level (<see cref="ILevelFogReading"/>, one per level session), which the 3D view shows.
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger and the level session services of <see cref="AddTombEditorMessenger"/> and <see cref="AddLevelSessionServices"/>, and the settings.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLevelFog(this IServiceCollection services)
    {
        services.TryAddScoped<ILevelFogReading, LevelFogReading>();

        return services.AddStartedWithLevelSession<ILevelFogReading>();
    }

    /// <summary>
    /// Registers the announcer of applied settings (<see cref="ISettingsAnnouncer"/>, one for the program).
    /// </summary>
    /// <param name="services">
    /// The service collection, with the messenger, the level session services and the lighting of <see cref="AddTombEditorMessenger"/>, <see cref="AddLevelSessionServices"/> and
    /// <see cref="AddTombEditorLighting"/>.
    /// </param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorSettingsAnnouncer(this IServiceCollection services)
    {
        services.TryAddSingleton<ISettingsAnnouncer, SettingsAnnouncer>();

        return services;
    }

    /// <summary>
    /// Registers the settings of the editor (one for the program, <see cref="TombEditorSettingsHost"/>): the declarations, the typed access and the files behind them. The host
    /// is started when it is first asked for, which reads the files and imports the old configuration once.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="files">The files of the settings, or <see langword="null"/> for the files of the user.</param>
    /// <param name="resolveTheme">Turns the theme elements of the old configuration into the id of a theme, or <see langword="null"/> to take its theme id as it is.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// A program that needs the settings before it builds its container (Tomb Editor reads them before anything else) starts the host itself and registers it first. The change
    /// notices run on the UI thread when the container has an <see cref="IUiDispatcher"/>.
    /// </remarks>
    public static IServiceCollection AddTombEditorSettings(this IServiceCollection services, TombEditorSettingsFiles? files = null, LegacyThemeResolver? resolveTheme = null)
    {
        services.TryAddSingleton(provider => TombEditorSettingsHost.Start(
            files ?? TombEditorSettingsFiles.ForUser(),
            resolveTheme,
            provider.GetService<ILoggerFactory>(),
            provider.GetService<IUiDispatcher>() is { } dispatcher ? CreatePost(dispatcher) : null));

        services.TryAddSingleton(static provider => provider.GetRequiredService<TombEditorSettingsHost>().Settings);
        services.TryAddSingleton(static provider => provider.GetRequiredService<TombEditorSettingsHost>().Registry);

        return services;
    }

    // A write or a reload can end on a pool thread; the notices reach every handler on the UI thread, without a hop when they already are there.
    private static Action<Action> CreatePost(IUiDispatcher dispatcher)
        => action =>
        {
            if (dispatcher.CheckAccess())
                action();
            else
                dispatcher.Post(action);
        };
}
