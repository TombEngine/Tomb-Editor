using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Pathfinding;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Pathfinding;

// The services as the program registers them, over settings in memory, with the test thread as the UI thread: a pause ends when the test says so, and what comes back from the pool runs when the
// test waits for it.
internal sealed class EnemyReachRig : IDisposable
{
    private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
    private readonly ServiceProvider _services;
    private readonly QueuedSynchronizationContext _context = new();
    private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;

    public EnemyReachRig()
    {
        CatalogSetup.EnsureLoaded();

        _services = new ServiceCollection().AddSingleton(_settingsHost.Settings).AddSingleton<IUiDispatcher>(Pauses)
            .AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport().AddTombEditorSelectionRepair()
            .AddTombEditorLighting().AddTombEditorDocuments().AddTombEditorSettingsAnnouncer().AddTombEditorEnemyReach()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        Host = _services.GetRequiredService<ILevelSessionHost>();
        Messenger.Register<EnemyReachRig, EnemyReachChangedMessage>(this, static (rig, _) => rig.Announced.Add(rig.Picture.State));
        SynchronizationContext.SetSynchronizationContext(_context);
    }

    public ILevelSessionHost Host { get; }

    public PauseDispatcher Pauses { get; } = new();

    // The states of the pictures that were announced.
    public List<EnemyReachState> Announced { get; } = [];

    public IMessenger Messenger => _services.GetRequiredService<IMessenger>();

    public IViewportService Viewport => _services.GetRequiredService<IViewportService>();

    public ISelectionService Selection => Host.Current!.Services.GetRequiredService<ISelectionService>();

    public ILevelDocument Document => Host.Current!.Services.GetRequiredService<ILevelDocument>();

    public EnemyReachPicture Picture => Host.Current!.Services.GetRequiredService<IEnemyReachService>().Current;

    public static MoveableInstance Moveable(uint slot, int x, int z)
        => new() { WadObjectId = new WadMoveableId(slot), Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit) };

    public void Open(Level level, bool isOn = true)
    {
        Host.Open(level);
        Selection.SelectRooms([level.ExistingRooms.First()]);
        Switch(isOn);
    }

    public void Switch(bool isOn)
    {
        _ = _settingsHost.Settings.SetAsync(ViewportSettings.ShowEnemyReach, isOn).Result;
        _services.GetRequiredService<ISettingsAnnouncer>().AnnounceApplied();
    }

    // Selects an object and waits for the picture of the level as it is.
    public EnemyReachPicture Show(ObjectInstance instance)
    {
        Selection.SelectObject(instance);
        return WaitForPicture();
    }

    // Ends the pause after an edit and waits for the new picture.
    public EnemyReachPicture EndPause()
    {
        Pauses.End();
        return WaitForPicture();
    }

    public EnemyReachPicture WaitForPicture()
    {
        PumpUntil(() => Picture is { IsOutdated: false, State: not EnemyReachState.Building });
        return Picture;
    }

    // Runs what comes back from the pool until nothing comes for a while.
    public void PumpIdle()
    {
        while (_context.RunPending(TimeSpan.FromMilliseconds(500)))
        { }
    }

    public void Dispose()
    {
        SynchronizationContext.SetSynchronizationContext(_previousContext);
        _services.Dispose();
    }

    private void PumpUntil(Func<bool> done)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(30);

        while (!done() && DateTime.UtcNow < end)
            _ = _context.RunPending(TimeSpan.FromMilliseconds(50));

        Assert.IsTrue(done(), $"The picture did not come in time: {Picture.State}, outdated {Picture.IsOutdated}.");
    }
}

// The thread of the test as the UI thread, with a pause that lasts until the test ends it.
internal sealed class PauseDispatcher : IUiDispatcher
{
    private Pause? _pause;

    public bool IsWaiting => _pause is not null;

    public void End()
    {
        Pause ended = _pause ?? throw new InvalidOperationException("No pause is running.");

        _pause = null;
        ended.Callback();
    }

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        Assert.IsNull(_pause, "Two pauses run at once.");
        return _pause = new Pause(this, callback);
    }

    public bool CheckAccess()
        => true;

    public void VerifyAccess() { }

    public void Invoke(Action callback)
        => callback();

    public T Invoke<T>(Func<T> callback)
        => callback();

    public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
        => throw new NotSupportedException();

    private sealed record Pause(PauseDispatcher Owner, Action Callback) : IDisposable
    {
        public void Dispose()
        {
            if (Owner._pause == this)
                Owner._pause = null;
        }
    }
}
