using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The log of the changes since the last save (<see cref="LevelChangeLog"/>): the steps of the user and of agents with their undo and redo, a step from before the save, the changes without a step and
/// how they are told from those of a step, a save that empties the log, and its bound.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelChangeLogTests
{
    [TestMethod]
    public void TheStepsOfEverybodyAreListedInOrder_WithWhoMadeThemAndWhatBecameOfThem()
    {
        using var rig = new Rig();

        rig.Reshape();

        using (AgentRunOrigin.BeginAgentRun())
            rig.Reshape();

        rig.Clock.Now += TimeSpan.FromMinutes(5);
        rig.Undo.Undo();
        rig.EndMoment();

        IReadOnlyList<LevelChangeRecord> changes = rig.Log.Read().Changes;

        CollectionAssert.AreEqual(
            new[] { (1, AgentRunOrigin.UserAuthor, AgentStepState.Applied), (2, AgentRunOrigin.AgentAuthor, AgentStepState.Undone) },
            changes.Select(static change => (change.Number, change.Author, change.State)).ToArray());
        Assert.IsTrue(changes.All(static change => change is { IsStep: true, IsFromBefore: false, InUndoHistory: true }));
        Assert.AreEqual((AgentRunOrigin.UserAuthor, Rig.Start, Rig.Start.AddMinutes(5)), (changes[1].LastPlayedBy, changes[1].Time, changes[1].LastTime));
        Assert.AreEqual(new UndoStepRoom(0, rig.Room.Name), changes[0].Rooms.Single());
        Assert.AreEqual(new UndoChangeCount(UndoChangeKind.Geometry, 1), changes[0].Counts.Single(), "The notice of the change belongs to the step and is no change of its own.");
    }

    [TestMethod]
    public void AChangeWithoutAStepIsListedByItself_AndGoesOnWhenItComesAgain()
    {
        using var rig = new Rig();

        rig.Workspace.Document.MarkChanged("A favorite was added");
        rig.EndMoment();
        rig.Clock.Now += TimeSpan.FromSeconds(3);
        rig.Workspace.Document.MarkChanged("A favorite was added");
        rig.EndMoment();
        rig.Workspace.Document.Announce(new LoadedWadsChangedMessage(WatchFiles: false));
        rig.EndMoment();

        IReadOnlyList<LevelChangeRecord> changes = rig.Log.Read().Changes;

        Assert.AreEqual(2, changes.Count);
        Assert.AreEqual(("A favorite was added", false, AgentStepState.Applied), (changes[0].Title, changes[0].IsStep, changes[0].State));
        Assert.AreEqual((Rig.Start, Rig.Start.AddSeconds(3)), (changes[0].Time, changes[0].LastTime));
        StringAssert.Contains(changes[1].Title, "wads");
        Assert.AreEqual(new UndoChangeCount(UndoChangeKind.LevelSettings, 1), changes[1].Counts.Single());
    }

    [TestMethod]
    public void TheNoticesOfAGestureBelongToTheStepThatBeganIt_AndTheOnesBeforeAStepToTheStepThatFollows()
    {
        using var rig = new Rig();

        // The step is recorded when the gesture begins, and the room changes with each move of the pointer.
        rig.Reshape();
        rig.EndMoment();
        rig.AnnounceGeometry();
        rig.EndMoment();

        Assert.AreEqual(1, rig.Log.Read().Changes.Count);

        // A change of another kind is none of that step.
        rig.Workspace.Document.Announce(new GameVersionChangedMessage());
        rig.EndMoment();

        Assert.IsFalse(rig.Log.Read().Changes[^1].IsStep);

        // A command that announces first and records its step in a later moment.
        rig.AnnounceGeometry();
        rig.EndMoment();

        Assert.AreEqual(3, rig.Log.Read().Changes.Count);

        rig.Reshape();
        rig.EndMoment();

        CollectionAssert.AreEqual(new[] { true, false, true }, rig.Log.Read().Changes.Select(static change => change.IsStep).ToArray());
    }

    [TestMethod]
    public void ASaveEmptiesTheLog_AndAnUndoOfAnOlderStepIsAChangeAfterIt()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.EndMoment();
        rig.Clock.Now += TimeSpan.FromMinutes(1);
        rig.Workspace.Document.MarkSaved();

        LevelChangeLogSnapshot saved = rig.Log.Read();

        Assert.AreEqual((0, Rig.Start.AddMinutes(1)), (saved.Changes.Count, saved.Since));

        rig.Undo.Undo();
        rig.EndMoment();

        LevelChangeRecord undone = rig.Log.Read().Changes.Single();

        Assert.IsTrue(undone is { Number: 1, IsStep: true, IsFromBefore: true, State: AgentStepState.Undone, InUndoHistory: true });
        Assert.AreEqual(new UndoStepRoom(0, rig.Room.Name), undone.Rooms.Single());
    }

    [TestMethod]
    public void AStepThatLeftTheHistoryStaysListed_AndTheLogKeepsTheNewestChanges()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.Undo.ClearAll();

        Assert.IsTrue(rig.Log.Read().Changes.Single() is { InUndoHistory: false, State: AgentStepState.Applied });

        for (int i = 0; i < LevelChangeLog.Capacity + 1; i++)
        {
            rig.Workspace.Document.MarkChanged("Change " + i);
            rig.EndMoment();
        }

        LevelChangeLogSnapshot log = rig.Log.Read();

        Assert.AreEqual((LevelChangeLog.Capacity, 2), (log.Changes.Count, log.DroppedCount));
        Assert.AreEqual((3, "Change 1"), (log.Changes[0].Number, log.Changes[0].Title));
    }

    [TestMethod]
    public void AnotherLevelHasALogOfItsOwn()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.Workspace.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(0, rig.Log.Read().Changes.Count);

        rig.Reshape();

        Assert.AreEqual(1, rig.Log.Read().Changes.Count);
    }

    // The services of the program with a clock and a UI thread that the test moves on.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;
        private readonly QueueDispatcher _dispatcher = new();

        public Rig()
        {
            _services = new ServiceCollection().AddSingleton(TestSettings.Create()).AddSingleton<IUiDispatcher>(_dispatcher).AddSingleton<TimeProvider>(Clock).AddTombEditorState()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Workspace = new Workspace(_services, Level.CreateSimpleLevel());
            EndMoment();
            Workspace.Document.MarkSaved();
        }

        public static DateTimeOffset Start { get; } = new(2020, 1, 2, 3, 4, 5, TimeSpan.Zero);

        public Clock Clock { get; } = new();

        public Workspace Workspace { get; }

        public EditorUndoManager Undo => Workspace.Undo;

        public LevelChangeLog Log => Workspace.Get<LevelChangeLog>();

        public Room Room => Workspace.Level.Rooms[0]!;

        public void Reshape()
        {
            Undo.PushGeometryChanged(Room);
            AnnounceGeometry();
        }

        public void AnnounceGeometry()
            => Workspace.Document.Announce(new RoomGeometryChangedMessage(Room));

        // Runs what waits for the UI thread to be free.
        public void EndMoment()
            => _dispatcher.RunAll();

        public void Dispose()
        {
            Workspace.Dispose();
            _services.Dispose();
        }
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Rig.Start;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    // A UI thread that is the thread of the test and runs posted work when the test says so.
    private sealed class QueueDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _posted = [];

        public void RunAll()
        {
            while (_posted.TryDequeue(out Action? callback))
                callback();
        }

        public bool CheckAccess() => true;

        public void VerifyAccess()
        {
        }

        public void Invoke(Action callback) => callback();

        public T Invoke<T>(Func<T> callback) => callback();

        public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
        {
            callback();
            return Task.CompletedTask;
        }

        public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal) => _posted.Enqueue(callback);

        public IDisposable Schedule(TimeSpan delay, Action callback) => throw new NotSupportedException();
    }
}
