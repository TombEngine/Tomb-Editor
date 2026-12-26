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
/// The log of the history of a level (<see cref="LevelChangeLog"/>): the steps of the user and of agents with their undo and redo, the changes without a step and how they are told from those of a
/// step, a save as a mark between them with what the file holds, and its bound.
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

        IReadOnlyList<LevelChangeRecord> changes = rig.Log.Read().Entries;

        CollectionAssert.AreEqual(
            new[] { (1, AgentRunOrigin.UserAuthor, AgentStepState.Applied), (2, AgentRunOrigin.AgentAuthor, AgentStepState.Undone) },
            changes.Select(static change => (change.Number, change.Author, change.State)).ToArray());
        Assert.IsTrue(changes.All(static change => change is { Kind: LevelHistoryEntryKind.Step, IsSinceSave: true, InUndoHistory: true }));
        CollectionAssert.AreEqual(new[] { true, false }, changes.Select(static change => change.IsUnsaved).ToArray(), "A step that was made and undone since the save leaves the level as its file is.");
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

        IReadOnlyList<LevelChangeRecord> changes = rig.Log.Read().Entries;

        Assert.AreEqual(2, changes.Count);
        Assert.AreEqual(("A favorite was added", LevelHistoryEntryKind.Change, AgentStepState.Applied, true), (changes[0].Title, changes[0].Kind, changes[0].State, changes[0].IsUnsaved));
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

        Assert.AreEqual(1, rig.Log.Read().Entries.Count);

        // A change of another kind is none of that step.
        rig.Workspace.Document.Announce(new GameVersionChangedMessage());
        rig.EndMoment();

        Assert.AreEqual(LevelHistoryEntryKind.Change, rig.Log.Read().Entries[^1].Kind);

        // A command that announces first and records its step in a later moment.
        rig.AnnounceGeometry();
        rig.EndMoment();

        Assert.AreEqual(3, rig.Log.Read().Entries.Count);

        rig.Reshape();
        rig.EndMoment();

        CollectionAssert.AreEqual(
            new[] { LevelHistoryEntryKind.Step, LevelHistoryEntryKind.Change, LevelHistoryEntryKind.Step },
            rig.Log.Read().Entries.Select(static change => change.Kind).ToArray());
    }

    [TestMethod]
    public void ASaveIsAMarkInTheHistory_AndEachChangeTellsWhetherTheFileHasIt()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.EndMoment();
        rig.Reshape();
        rig.EndMoment();
        rig.Undo.Undo();
        rig.EndMoment();
        rig.Clock.Now += TimeSpan.FromMinutes(1);
        rig.Workspace.Document.MarkSaved();

        LevelChangeLogSnapshot saved = rig.Log.Read();

        CollectionAssert.AreEqual(
            new[] { LevelHistoryEntryKind.Step, LevelHistoryEntryKind.Step, LevelHistoryEntryKind.Save },
            saved.Entries.Select(static entry => entry.Kind).ToArray());
        Assert.AreEqual((3, Rig.Start.AddMinutes(1), Rig.Start), (saved.LastSave!.Number, saved.LastSave.Time, saved.Start));
        Assert.IsTrue(saved.Entries.All(static entry => entry is { IsUnsaved: false, IsSinceSave: false }), "The file is as the level.");

        // The first step is in the file and is taken back now.
        rig.Undo.Undo();
        rig.EndMoment();

        IReadOnlyList<LevelChangeRecord> undone = rig.Log.Read().Entries;

        Assert.IsTrue(undone[0] is { State: AgentStepState.Undone, IsUnsaved: true, IsSinceSave: true, InUndoHistory: true });
        Assert.IsTrue(undone[1] is { State: AgentStepState.Undone, IsUnsaved: false, IsSinceSave: false, InUndoHistory: true });

        rig.Undo.Redo();
        rig.EndMoment();

        Assert.IsTrue(rig.Log.Read().Entries[0] is { State: AgentStepState.Applied, IsUnsaved: false, IsSinceSave: true });

        // The change that was announced just before the save is in the file, and one of the same name after the save is a new change.
        rig.Workspace.Document.MarkChanged("A favorite was added");
        rig.Workspace.Document.MarkSaved();
        rig.Workspace.Document.MarkChanged("A favorite was added");

        CollectionAssert.AreEqual(
            new[] { (4, LevelHistoryEntryKind.Change, false), (5, LevelHistoryEntryKind.Save, false), (6, LevelHistoryEntryKind.Change, true) },
            rig.Log.Read().Entries.Skip(3).Select(static entry => (entry.Number, entry.Kind, entry.IsUnsaved)).ToArray());
    }

    [TestMethod]
    public void AStepThatLeftTheUndoHistoryStaysListed()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.Undo.ClearAll();

        Assert.IsTrue(rig.Log.Read().Entries.Single() is { InUndoHistory: false, State: AgentStepState.Applied, IsUnsaved: true });
    }

    [TestMethod]
    public void AFullLogDropsTheOldestEntries_ButNoStepThatCanStillBeUndone()
    {
        using var rig = new Rig();

        rig.Workspace.Document.MarkChanged("Change 0");
        rig.EndMoment();
        rig.Reshape();
        rig.EndMoment();

        for (int i = 1; i <= LevelChangeLog.Capacity; i++)
        {
            rig.Workspace.Document.MarkChanged("Change " + i);
            rig.EndMoment();
        }

        LevelChangeLogSnapshot log = rig.Log.Read();

        Assert.AreEqual((LevelChangeLog.Capacity, 2), (log.Entries.Count, log.DroppedCount));
        Assert.IsTrue(log.Entries[0] is { Number: 2, Kind: LevelHistoryEntryKind.Step, InUndoHistory: true });
        Assert.AreEqual((4, "Change 2"), (log.Entries[1].Number, log.Entries[1].Title));
    }

    [TestMethod]
    public void AnotherLevelHasALogOfItsOwn()
    {
        using var rig = new Rig();

        rig.Reshape();
        rig.Workspace.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(0, rig.Log.Read().Entries.Count);

        rig.Reshape();

        Assert.AreEqual(1, rig.Log.Read().Entries.Count);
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
            Workspace.Document.MarkOpened();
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
