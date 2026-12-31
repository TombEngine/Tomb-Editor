using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The ways as extensions ask for them. The test thread is the UI thread, and a reason for a refusal is its key.
/// </summary>
internal sealed class WaysRig : IDisposable
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(60);

    private readonly TombEditorSettingsHost _settings = TombEditorSettingsHost.CreateInMemory();
    private readonly QueuedSynchronizationContext _context = new();
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
    private readonly ServiceProvider _services;

    public WaysRig()
    {
        CatalogSetup.EnsureLoaded();
        SynchronizationContext.SetSynchronizationContext(_context);

        _services = new ServiceCollection().AddSingleton(_settings.Settings).AddSingleton<IUiDispatcher>(new SynchronizationContextDispatcher())
            .AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport().AddTombEditorSelectionRepair()
            .AddTombEditorLighting().AddTombEditorDocuments().AddTombEditorSettingsAnnouncer().AddTombEditorEnemyReach().AddScoped<LevelGround>().BuildServiceProvider();

        IUiDispatcher dispatcher = _services.GetRequiredService<IUiDispatcher>();
        Info = new OpenLevelInfo(Sessions, _services.GetRequiredService<ICurrent<ILevelDocument>>(), new LevelReader(Ids), new SectorReader(Ids), new DrawnRoomReader(Ids),
            _services.GetRequiredService<ICurrent<ILevelLighting>>(), _services.GetRequiredService<IMessenger>(), Ids, new ExtensionNotices(new SilentMessages()), dispatcher);
        Enemies = new EnemyWays(Sessions, _services.GetRequiredService<ICurrent<PathfindingBoxes>>(), Info, Ids, static reason => reason, dispatcher);
        Lara = new LaraWays(Sessions, _services.GetRequiredService<ICurrent<LevelGround>>(), Info, Ids, static reason => reason, dispatcher);
    }

    public LevelIds Ids { get; } = new();

    public OpenLevelInfo Info { get; }

    public IEnemyWays Enemies { get; }

    public ILaraWays Lara { get; }

    public ILevelSessionHost Sessions => _services.GetRequiredService<ILevelSessionHost>();

    public ILevelDocument Document => _services.GetRequiredService<ICurrent<ILevelDocument>>().Value;

    public PathfindingBoxes Boxes => _services.GetRequiredService<ICurrent<PathfindingBoxes>>().Value;

    /// <summary>Changes the floor of a sector as an edit does.</summary>
    public void RaiseFloor(Room room, int x, int z, int height)
    {
        room.Sectors[x, z].Floor.SetHeight(height);
        room.Rebuild(relight: false);
        Document.Announce(new RoomGeometryChangedMessage(room));
    }

    public LevelPlace Place(Room room, int x, int z)
        => new(Ids.GetId(room), x, z);

    /// <summary>Runs one round of what waits for the UI thread.</summary>
    public void Pump()
        => _ = _context.RunPending(TimeSpan.FromMilliseconds(10));

    /// <summary>Starts a question on another thread and runs only its first steps on the UI thread, so it cannot be done yet, however fast it is.</summary>
    public Task<T> Begin<T>(Func<Task<T>> ask, int steps)
    {
        Pump();
        Task<T> question = Task.Run(ask);

        for (int i = 0; i < steps; i++)
            Assert.IsTrue(_context.RunNext(s_patience), "The step never comes.");

        return question;
    }

    public T WaitFor<T>(Task<T> task)
    {
        WaitForEnd(task);

        return task.GetAwaiter().GetResult();
    }

    /// <summary>Waits until a task was canceled.</summary>
    public void WaitForCancel(Task task)
    {
        WaitForEnd(task);
        Assert.IsTrue(task.IsCanceled, task.Status.ToString());
    }

    public void Dispose()
    {
        Info.Dispose();
        _services.Dispose();
        _settings.Dispose();
        SynchronizationContext.SetSynchronizationContext(_previousContext);
    }

    private void WaitForEnd(Task task)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (!task.IsCompleted)
        {
            Assert.IsTrue(watch.Elapsed < s_patience, "It never comes.");
            Pump();
        }
    }

    private sealed class SilentMessages : IExtensionMessages
    {
        public void Show(string text, MessageKind kind = MessageKind.Information)
        { }
    }
}
