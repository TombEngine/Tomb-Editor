using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The services of the program over an open level, started as the program starts them, without a window. A test asks it for the services that the code under test takes, changes the level through them and reads the result there.
/// </summary>
/// <remarks>
/// The services that most tests need have a name here; every other one comes from <see cref="Get{T}"/>. A service of the level is the one of the level that is open at the moment of the call.
/// </remarks>
public sealed class Workspace : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly ServiceProvider? _ownServices;

    /// <summary>Starts services of its own, which hold the state of the program, and opens a level.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="level">The level.</param>
    /// <param name="thread">The UI thread, or <see langword="null"/> for the thread of each caller.</param>
    public Workspace(ISettings settings, Level level, SynchronizationContext? thread = null)
    {
        _services = _ownServices = new ServiceCollection().AddSingleton(settings)
            .AddSingleton<ILocalizationService>(static _ => new LocalizationService(AppLocalization.CreateEnglish())).AddTombEditorState().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        Start(level, thread);
    }

    /// <summary>Starts the services of a container of the test, which ends with the test and not with the workspace, and opens a level.</summary>
    /// <param name="services">The container.</param>
    /// <param name="level">The level.</param>
    /// <param name="thread">The UI thread, or <see langword="null"/> for the thread of each caller.</param>
    public Workspace(IServiceProvider services, Level level, SynchronizationContext? thread = null)
    {
        _services = services;

        Start(level, thread);
    }

    /// <summary>Opens a new level with one room.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="settings">The settings, or <see langword="null"/> for the ones of a new user.</param>
    /// <param name="thread">The UI thread, or <see langword="null"/> for the thread of each caller.</param>
    /// <returns>The workspace.</returns>
    public static Workspace Create(TRVersion.Game version = TRVersion.Game.TombEngine, ISettings? settings = null, SynchronizationContext? thread = null)
        => new(settings ?? TestSettings.Create(), Level.CreateSimpleLevel(version), thread);

    /// <summary>Gets the open level.</summary>
    public Level Level => Get<LevelSession>().Level;

    /// <summary>Gets the selected room.</summary>
    public Room Room => Selection.Room ?? throw new AssertFailedException("No room is selected.");

    /// <summary>Gets the settings.</summary>
    public ISettings Settings => Get<ISettings>();

    /// <summary>Gets the notices and the unsaved mark of the level.</summary>
    public ILevelDocument Document => Get<ILevelDocument>();

    /// <summary>Gets the selection.</summary>
    public ISelectionService Selection => Get<ISelectionService>();

    /// <summary>Gets the texture, the items and the color that the user picked.</summary>
    public IPickService Picks => Get<IPickService>();

    /// <summary>Gets the undo history of the level.</summary>
    public EditorUndoManager Undo => Get<EditorUndoManager>();

    /// <summary>Gets the lighting of the rooms.</summary>
    public ILevelLighting Lighting => Get<ILevelLighting>();

    /// <summary>Gets the mode, the tool and the action.</summary>
    public IModeService Modes => Get<IModeService>();

    /// <summary>Gets a service of the open level or of the program.</summary>
    /// <typeparam name="T">The service.</typeparam>
    /// <returns>The service.</returns>
    public T Get<T>() where T : class
        => (_services.GetRequiredService<ILevelSessionHost>().Current ?? throw new AssertFailedException("No level is open.")).Services.GetRequiredService<T>();

    /// <summary>Gets the selected object as what it must be here.</summary>
    /// <typeparam name="T">The type of the object.</typeparam>
    /// <returns>The object.</returns>
    public T Selected<T>() where T : ObjectInstance
        => Selection.Object as T ?? throw new AssertFailedException($"The selected object is {Selection.Object?.GetType().Name ?? "none"} and not {typeof(T).Name}.");

    /// <summary>Gets the action that was started as what it must be here.</summary>
    /// <typeparam name="T">The type of the action.</typeparam>
    /// <returns>The action.</returns>
    public T StartedAction<T>() where T : class, IEditorAction
        => Modes.Action as T ?? throw new AssertFailedException($"The action is {Modes.Action?.GetType().Name ?? "none"} and not {typeof(T).Name}.");

    /// <summary>Opens another level, which ends the one that is open.</summary>
    /// <param name="level">The level.</param>
    public void Open(Level level)
        => Get<ILevelOpener>().Open(level);

    /// <summary>Hears every message that a view can hear, in the place that a view has which registers now.</summary>
    /// <param name="handler">Takes the message.</param>
    /// <returns>What ends the listening.</returns>
    public IDisposable Hear(Action<object> handler)
        => new MessageListener(_services.GetRequiredService<Events.ViewMessages>(), handler);

    /// <summary>Ends the services that the workspace started. Of the container of a test it stops the watcher of the level files only.</summary>
    public void Dispose()
    {
        if (_ownServices is { } services)
            services.Dispose();
        else
            _services.GetRequiredService<EditorStart>().Stop();
    }

    private void Start(Level level, SynchronizationContext? thread)
        => _services.GetRequiredService<EditorStart>().Start(thread ?? new ImmediateSynchronizationContext(), level);
}
