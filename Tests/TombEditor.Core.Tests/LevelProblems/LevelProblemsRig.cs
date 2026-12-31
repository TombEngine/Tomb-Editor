using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.LevelProblems;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.LevelProblems;

// A level of two rooms in a session of the registrations of the editor, with a 3D view attached to the camera requests.
internal sealed class LevelProblemsRig : IDisposable
{
    private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
    private readonly ServiceProvider _services;

    public LevelProblemsRig(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton(_settingsHost.Settings);
        services.AddTombEditorLevelProblems();
        configure?.Invoke(services);
        _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport().AddTombEditorRoomNavigation()
            .AddTombEditorLighting().AddTombEditorDocuments()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        _ = _services.GetRequiredService<CameraRequests>().Attach(View);
        Messenger.Register<LevelProblemsRig, LevelProblemsChangedMessage>(this, static (rig, message) => rig.Announced.Add(message));

        Other = new Room(Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");
        Level.Rooms[1] = Other;
        Open(Level);
    }

    public Level Level { get; } = Level.CreateSimpleLevel();

    public Room Room => Level.Rooms[0];

    public Room Other { get; }

    public List<LevelProblemsChangedMessage> Announced { get; } = [];

    public RecordingCameraView View { get; } = new();

    // The one of the open level.
    public ILevelProblemList Problems => Get<ILevelProblemList>();

    public LevelProblemNavigation Navigation => Get<LevelProblemNavigation>();

    public ILevelDocument Document => Get<ILevelDocument>();

    public IMessenger Messenger => _services.GetRequiredService<IMessenger>();

    public ISelectionService Selection => Get<ISelectionService>();

    /// <summary>Checks the level with the checks of the program and waits for the end.</summary>
    public void Check()
        => Assert.AreEqual(LevelCheckEnd.Done, Problems.CheckAsync().GetAwaiter().GetResult());

    public void Open(Level level)
        => _ = _services.GetRequiredService<ILevelOpener>().Open(level);

    /// <summary>Gets a service of the program.</summary>
    public T GetService<T>() where T : notnull
        => _services.GetRequiredService<T>();

    public void Dispose()
    {
        _services.Dispose();
        _settingsHost.Dispose();
    }

    private T Get<T>() where T : notnull
        => _services.GetRequiredService<ILevelSessionHost>().Current!.Services.GetRequiredService<T>();
}
