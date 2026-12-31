using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.ExceptionServices;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Statistics;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Statistics;

/// <summary>
/// The statistics of a level session: counted when the session starts, when the selected rooms change and when the level document announces a change of what they count,
/// from what the level held when the count started, also when the level changes meanwhile, announced on the thread that asked, merged while a count runs, kept with what the last compile made,
/// and silent while the bar is hidden or once the session ended.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelStatisticsServiceTests
{
    private static readonly CompiledLevelCounts s_compiled = new(Boxes: 120, Overlaps: 340, TextureInfos: 56);

    [TestMethod]
    public void ASessionCountsItsLevelWhenItStarts_AndAnnouncesTheCountOnTheThreadThatAskedForIt()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room other = AddRoom(level);

        level.Rooms[0].AddObject(level, new CameraInstance { Position = Center(1, 1) });
        other.AddObject(level, new StaticInstance { Position = Center(1, 1) });

        LevelSession session = rig.Host.Open(level);

        rig.PumpUntil(() => rig.Announced.Count == 1);

        LevelStatisticsChangedMessage announced = rig.Announced.Single();
        var statistics = session.Services.GetRequiredService<ILevelStatistics>();

        Assert.AreEqual(LevelStatistics.Empty, announced.Previous);
        Assert.AreEqual(2, announced.Current.RoomCount);
        Assert.AreEqual(ObjectCounts.None with { Cameras = 1, Statics = 1 }, announced.Current.LevelObjects);
        Assert.AreEqual(ObjectCounts.None with { Cameras = 1 }, announced.Current.RoomObjects, "The selected room is the first room of the level.");
        Assert.IsNull(announced.Current.Compiled);
        Assert.AreEqual(announced.Current, statistics.Current);
        CollectionAssert.AreEqual(new[] { Environment.CurrentManagedThreadId }, rig.AnnouncedOnThreads);
    }

    [TestMethod]
    public void NothingIsCountedWhileTheStatisticsBarIsHidden_AndTheNextRequestAfterItIsShownCounts()
    {
        using var rig = new Rig(showStatistics: false);
        ILevelStatistics statistics = rig.Open(Level.CreateSimpleLevel());

        statistics.Recount();
        rig.PumpIdle();

        Assert.AreEqual(0, rig.Announced.Count);
        Assert.AreEqual(LevelStatistics.Empty, statistics.Current);

        rig.ShowStatistics(true);
        statistics.Recount();
        rig.PumpUntil(() => rig.Announced.Count == 1);

        Assert.AreEqual(1, statistics.Current.RoomCount);
    }

    [TestMethod]
    public void ACountThatFindsNothingNewAnnouncesNothing_ButACountOfTheSelectedRoomIsAnnouncedEvenWhenItIsTheSame()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room other = AddRoom(level);
        ILevelStatistics statistics = rig.OpenAndCount(level);

        statistics.Recount();
        statistics.RecountRoom(other);
        rig.PumpIdle();

        Assert.AreEqual(1, rig.Announced.Count, "Neither a count that finds the same nor a change of a room that is not selected is announced.");

        statistics.RecountRoom(level.Rooms[0]);
        rig.PumpUntil(() => rig.Announced.Count == 2);

        Assert.AreEqual(rig.Announced[1].Previous, rig.Announced[1].Current);
    }

    [TestMethod]
    public void RequestsMadeWhileACountRuns_AreCountedOnceAfterIt_WithTheLevelAsItIsThen()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        ILevelStatistics statistics = rig.Open(level);

        AddRoom(level);
        statistics.Recount();
        statistics.Recount();
        statistics.Recount();
        rig.PumpIdle();

        CollectionAssert.AreEqual(new[] { 1, 2 }, rig.Announced.Select(static message => message.Current.RoomCount).ToArray());
        Assert.AreEqual(2, statistics.Current.RoomCount);
    }

    [TestMethod]
    public void ALevelThatChangesWhileACountRuns_IsCountedAsItWas_WithoutAFailure()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var failures = new ConcurrentQueue<Exception>();

        for (int i = 0; i < 2000; i++)
            room.AddObject(level, new CameraInstance { Position = Center(1, 1) });

        ILevelStatistics statistics = rig.OpenAndCount(level);

        AppDomain.CurrentDomain.FirstChanceException += Note;

        try
        {
            for (int round = 0; round < 50; round++)
            {
                int asked = rig.Announced.Count;
                int cameras = room.Objects.Count;

                statistics.CompilationCompleted(s_compiled);

                // The count that was just asked for runs now.
                for (int i = 0; i < 20; i++)
                    room.RemoveObject(level, room.Objects[^1]);

                rig.PumpUntil(() => rig.Announced.Count > asked);

                Assert.AreEqual(cameras, rig.Announced[asked].Current.LevelObjects.Cameras, "Round " + round);
            }
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= Note;
        }

        Assert.AreEqual(0, failures.Count, failures.TryPeek(out Exception? first) ? first.ToString() : null);

        // The statistics of the level, not the assertions of the other tests or of this one.
        void Note(object? sender, FirstChanceExceptionEventArgs e)
        {
            if (e.Exception is ArgumentOutOfRangeException or InvalidOperationException)
                failures.Enqueue(e.Exception);
        }
    }

    [TestMethod]
    public void ACompileIsKeptWithTheStatistics_AndAnnouncedEvenWhenItIsTheSame_AndANewLevelStartsWithoutIt()
    {
        using var rig = new Rig();
        ILevelStatistics statistics = rig.OpenAndCount(Level.CreateSimpleLevel());

        statistics.CompilationCompleted(s_compiled);
        rig.PumpUntil(() => rig.Announced.Count == 2);
        statistics.CompilationCompleted(s_compiled);
        rig.PumpUntil(() => rig.Announced.Count == 3);

        Assert.AreEqual(s_compiled, rig.Announced[1].Current.Compiled);
        Assert.AreEqual(rig.Announced[2].Previous, rig.Announced[2].Current);

        ILevelStatistics next = rig.OpenAndCount(Level.CreateSimpleLevel());

        Assert.IsNull(next.Current.Compiled, "What a compile made belongs to the level that was compiled.");
        Assert.AreEqual(s_compiled, statistics.Current.Compiled, "The statistics of a session that ended keep their last values.");
    }

    [TestMethod]
    public void AppliedSettingsCountTheLevelAgain()
    {
        using var rig = new Rig(showStatistics: false);
        Level level = Level.CreateSimpleLevel();
        ILevelStatistics statistics = rig.Open(level);

        rig.ShowStatistics(true);
        rig.Messenger.SendThroughSession(new SettingsAppliedMessage(UpdateKeyboardShortcuts: false, UpdateLayout: false, UpdateToolbarLayout: false), rig.Host.Current);
        rig.PumpUntil(() => rig.Announced.Count == 1);

        Assert.AreEqual(1, statistics.Current.RoomCount, "Settings that show the statistics bar count the level.");
    }

    [TestMethod]
    public void ACompileOnAThreadOfItsOwnIsAnnouncedOnTheUiThread_BeforeTheCompilerGoesOn_AndNotAfterTheSessionEnded()
    {
        using var uiThread = new UiThread();
        using var rig = new Rig(showStatistics: false, uiThread);
        ILevelStatistics statistics = rig.Open(Level.CreateSimpleLevel());
        var threads = new List<int>();

        rig.Messenger.Register<List<int>, LevelCompiledMessage>(threads, static (log, message) => log.Add(message.Counts == s_compiled ? Environment.CurrentManagedThreadId : 0));

        statistics.CompilationCompleted(s_compiled);

        CollectionAssert.AreEqual(new[] { uiThread.Id }, threads);

        _ = rig.Open(Level.CreateSimpleLevel());
        statistics.CompilationCompleted(s_compiled);

        Assert.AreEqual(1, threads.Count);
    }

    [TestMethod]
    public void AChangeOfTheSelectedRoomsCountsTheNewSelectedRoom()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room other = AddRoom(level);

        other.AddObject(level, new StaticInstance { Position = Center(1, 1) });
        other.AddObject(level, new StaticInstance { Position = Center(2, 1) });

        ILevelStatistics statistics = rig.OpenAndCount(level);

        rig.Selection.SelectRooms([other]);
        rig.PumpUntil(() => rig.Announced.Count == 2);

        Assert.AreEqual(2, statistics.Current.RoomObjects.Statics);
        Assert.AreEqual(2, statistics.Current.LevelObjects.Statics);
    }

    [TestMethod]
    public void AChangeAnnouncedByTheDocumentCountsAgain_AndAChangeOfARoomCountsItOnlyWhenItIsTheSelectedRoom()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room other = AddRoom(level);
        ILevelStatistics statistics = rig.OpenAndCount(level);
        var mesh = new StaticInstance { Position = Center(1, 1) };

        level.Rooms[0].AddObject(level, mesh);
        rig.Document.Announce(new ObjectChangedMessage(level.Rooms[0], mesh, ObjectChangeType.Add));
        rig.PumpUntil(() => rig.Announced.Count == 2);

        Assert.AreEqual(1, statistics.Current.LevelObjects.Statics);
        Assert.AreEqual(1, statistics.Current.RoomObjects.Statics);

        rig.Document.Announce(new RoomGeometryChangedMessage(other));
        rig.PumpIdle();

        Assert.AreEqual(2, rig.Announced.Count, "A change of a room that is not selected counts nothing.");

        rig.Document.Announce(new RoomGeometryChangedMessage(level.Rooms[0]));
        rig.PumpUntil(() => rig.Announced.Count == 3);

        Assert.AreEqual(rig.Announced[2].Previous, rig.Announced[2].Current, "A count of the selected room is announced even when it is the same.");

        rig.Document.Announce(new EventSetsChangedMessage());
        rig.PumpIdle();

        Assert.AreEqual(3, rig.Announced.Count, "A change that the statistics do not count asks for no count.");
    }

    [TestMethod]
    public void TheStatisticsOfASessionThatEnded_AnnounceNothing_EvenForACountThatWasRunning()
    {
        using var rig = new Rig();
        ILevelStatistics ended = rig.Open(Level.CreateSimpleLevel());
        Level next = Level.CreateSimpleLevel();

        AddRoom(next);
        _ = rig.Open(next);
        ended.Recount();
        ended.CompilationCompleted(s_compiled);
        rig.PumpIdle();

        CollectionAssert.AreEqual(new[] { 2 }, rig.Announced.Select(static message => message.Current.RoomCount).ToArray(), "Only the level that is open is announced.");
        Assert.AreEqual(LevelStatistics.Empty, ended.Current);
    }

    private static Room AddRoom(Level level)
    {
        var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.One, "Other");

        level.Rooms[1] = room;

        return room;
    }

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);

    // The services as the program registers them, over settings in memory (scope validation on), with the test thread as the UI thread: callbacks posted to it run when
    // the test pumps them.
    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settingsHost = TombEditorSettingsHost.CreateInMemory();
        private readonly ServiceProvider _services;
        private readonly QueuedSynchronizationContext _context = new();
        private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;

        public Rig(bool showStatistics = true, IUiDispatcher? dispatcher = null)
        {
            ShowStatistics(showStatistics);

            var services = new ServiceCollection();

            services.AddSingleton(_settingsHost.Settings);

            if (dispatcher is not null)
                services.AddSingleton(dispatcher);

            _services = services.AddTombEditorMessenger().AddTombEditorNotifications().AddLevelSessionServices().AddTombEditorModes().AddTombEditorViewport()
                .AddTombEditorLighting().AddTombEditorDocuments().AddTombEditorStatistics()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            _services.GetRequiredService<IMessenger>().Register<Rig, LevelStatisticsChangedMessage>(this, static (rig, message) =>
            {
                rig.Announced.Add(message);
                rig.AnnouncedOnThreads.Add(Environment.CurrentManagedThreadId);
            });

            SynchronizationContext.SetSynchronizationContext(_context);
        }

        public ILevelSessionHost Host { get; }

        public List<LevelStatisticsChangedMessage> Announced { get; } = [];

        public List<int> AnnouncedOnThreads { get; } = [];

        public ISelectionService Selection
            => Host.Current!.Services.GetRequiredService<ISelectionService>();

        public ILevelDocument Document
            => Host.Current!.Services.GetRequiredService<ILevelDocument>();

        public void ShowStatistics(bool show)
            => _ = _settingsHost.Settings.SetAsync(UiStateSettings.CurrentLayout, LayoutState.Default with { ShowStats = show }).Result;

        public IMessenger Messenger
            => _services.GetRequiredService<IMessenger>();

        public ILevelStatistics Open(Level level)
            => Host.Open(level).Services.GetRequiredService<ILevelStatistics>();

        // Opens a level and waits for its first count.
        public ILevelStatistics OpenAndCount(Level level)
        {
            int before = Announced.Count;
            ILevelStatistics statistics = Open(level);

            PumpUntil(() => Announced.Count == before + 1);

            return statistics;
        }

        public void PumpUntil(Func<bool> done)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(10);

            while (!done() && DateTime.UtcNow < end)
                _ = _context.RunPending(TimeSpan.FromMilliseconds(50));

            Assert.IsTrue(done(), "The count did not end in time.");
        }

        // Runs the callbacks posted to the UI thread until none comes for a while: every count that was asked for has ended.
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
    }
}
