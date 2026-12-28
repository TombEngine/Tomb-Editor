using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using TombEditor.Commands.LevelFiles;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Rooms;
using TombEditor.Tests.Composition;
using TombEditor.Triggers;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The undo step of a stroke of an extension among the other steps, the saves and the undo blocks of the editor.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ToolStrokeHistoryTests
{
    private const int Patience = 10000;
    private const int Seeds = 100;

    private static readonly FieldInfo s_objects = typeof(Room).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Single(static field => field.FieldType == typeof(List<PositionBasedObjectInstance>));

    // An undo puts a deleted object at the end of the list of its room, with a stroke as without one, so the levels are compared with their objects in the order in which they were first seen.
    private readonly ConditionalWeakTable<object, object> _order = [];
    private int _seen;

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void RandomStrokes_CancelledAndEnded_LeaveTheLevelAndTheHistoryRight(TRVersion.Game version)
    {
        int applied = 0;
        int takenBack = 0;
        int kept = 0;

        for (int seed = 0; seed < Seeds; seed++)
        {
            var random = new Random(seed);
            using var rig = new LevelEditRig(version);
            EditorUndoManager undo = rig.Workspace.Undo;
            string first = Save(rig);

            for (int round = 0; round < 6; round++)
            {
                string where = $"seed {seed}, round {round}";

                for (int count = random.Next(3); count > 0; count--)
                    rig.Apply(CreateEdit(rig, random));

                for (int count = random.Next(3); count > 0; count--)
                    undo.Undo();

                string before = Save(rig);
                var history = GetHistory(undo);
                var work = new GuidedStroke(rig);
                bool isAlone = true;

                for (int count = random.Next(6); count > 0; count--)
                {
                    if (random.Next(10) < 7)
                    {
                        LevelEditOutcome outcome = work.Apply(CreateEdit(rig, random));

                        applied += outcome.Kind is LevelEditOutcomeKind.Applied ? 1 : 0;
                        continue;
                    }

                    // While the stroke holds changes, undo and redo are refused.
                    bool isHeld = work.Stroke.Step is { IsOpen: true, HasChanges: true };

                    switch (random.Next(8))
                    {
                        case < 3:
                            isAlone &= isHeld || !undo.UndoPossible;
                            undo.Undo();
                            break;

                        case < 6:
                            isAlone &= isHeld || !undo.RedoPossible;
                            undo.Redo();
                            break;

                        case 6:
                            isAlone = false;
                            rig.Workspace.Get<RoomNames>().Rename(rig.Hall, "Hand" + random.Next(1000));
                            break;

                        default:
                            isAlone &= !isHeld;
                            undo.BlockUndo("A window is open.").Dispose();
                            break;
                    }
                }

                string after = Save(rig);
                bool isOver = work.Stroke.Step is { IsOpen: false, HasChanges: true };

                if (random.Next(2) == 0)
                {
                    work.Strokes.Cancel(work.Stroke);

                    if (isAlone)
                    {
                        takenBack++;
                        Assert.AreEqual(before, Save(rig), "Cancelled, " + where);
                        Assert.AreEqual(history, GetHistory(undo), where);
                    }
                    else if (isOver)
                    {
                        kept++;
                        Assert.AreEqual(after, Save(rig), "Cancelled after the end of its step, " + where);
                    }

                    work.End();
                }
                else
                {
                    work.Strokes.Release(work.Stroke);
                    work.End();
                    Assert.AreEqual(after, Save(rig), "Ended, " + where);
                }

                if (undo.RedoPossible)
                {
                    string now = Save(rig);

                    undo.Redo();
                    undo.Undo();
                    Assert.AreEqual(now, Save(rig), "What could be redone, " + where);
                }
            }

            RedoAll(undo);

            string last = Save(rig);

            while (undo.UndoPossible)
                undo.Undo();

            Assert.AreEqual(first, Save(rig), $"All undone, seed {seed}");
            RedoAll(undo);
            Assert.AreEqual(last, Save(rig), $"All redone, seed {seed}");
        }

        Console.WriteLine($"{applied} edits applied, {takenBack} strokes taken back, {kept} cancelled after the end of their step");
        Assert.IsTrue(applied > 200 && takenBack > 50 && kept > 5, "The strokes did too little to tell anything.");
    }

    // The event set editor changes the event sets of the level without a step for each change, so nothing older may come back while it is open.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnUndoBlock_EndsTheStep_SoAStrokeThatIsGivenUpBringsNothingBack(bool isFailure)
    {
        using var rig = new LevelEditRig(TRVersion.Game.TombEngine);
        var doorEvents = new VolumeEventSet { Name = "Door" };
        var volume = new BoxVolumeInstance { EventSet = doorEvents };

        rig.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "First" });
        rig.Level.Settings.VolumeEventSets.Add(doorEvents);
        rig.Hall.AddObject(rig.Level, volume);

        var work = new GuidedStroke(rig);

        Assert.AreEqual(LevelEditOutcomeKind.Applied, work.Apply(new DeleteObject(rig.IdOf(volume))).Kind);
        work.Strokes.Release(work.Stroke);

        using (rig.Workspace.Undo.BlockUndo("The event sets are open."))
        {
            rig.Workspace.Get<EventSetDeletion>().Delete(doorEvents, recordUndo: false);
            Assert.AreEqual("The event sets are open.", work.Apply(new DeleteObject(rig.IdOf(rig.Wolf))).Reason);

            if (isFailure)
                work.End(new InvalidOperationException("It broke."));
            else
                work.Strokes.CancelAll();

            Assert.IsNull(volume.Room);
        }

        Assert.AreEqual("Paint", rig.Workspace.Undo.Bridge.NextUndoDescription);

        using var file = new MemoryStream(Convert.FromHexString(rig.Save()));
        Level loaded = Prj2Loader.LoadFromPrj2("level.prj2", file, new ProgressReporterSimple(), default, new Prj2Loader.Settings());

        Assert.IsFalse(loaded.GetAllObjects().OfType<VolumeInstance>().Any());
        work.End();
    }

    [TestMethod]
    public void ASave_EndsTheStep_SoTheHistoryAndTheFileAgree()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            using var rig = new LevelEditRig();
            var history = rig.Services.GetRequiredService<ILevelHistory>();
            var work = new GuidedStroke(rig);

            work.Apply(new DeleteObject(rig.IdOf(rig.Wolf)));
            work.Strokes.Release(work.Stroke);
            ActivatorUtilities.CreateInstance<LevelFileServices>(rig.Services, new RecordedRecentLevelFiles()).WriteTo(Path.Combine(folder.FullName, "level.prj2"));

            CollectionAssert.AreEqual(new[] { LevelHistoryKind.Changed, LevelHistoryKind.Saved }, history.Entries.Select(static entry => entry.Kind).ToArray());
            Assert.IsFalse(history.HasUnsavedChanges);
            Assert.AreEqual("The undo step of the stroke has ended, because something else was done with the level meanwhile.", work.Apply(new DeleteObject(rig.IdOf(rig.Tree))).Reason);

            work.Strokes.Cancel(work.Stroke);
            work.End();
            Assert.IsNull(rig.Wolf.Room, "The file does not have it either.");
            Assert.AreEqual(0, history.EntriesSinceSave.Count);
            Assert.IsFalse(history.HasUnsavedChanges);

            rig.Workspace.Undo.Undo();
            Assert.IsNotNull(rig.Wolf.Room);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void AnUndoMeanwhile_IsRefusedWithTheNameOfTheTool()
    {
        using var rig = new LevelEditRig();
        var work = new GuidedStroke(rig);

        work.Apply(new DeleteObject(rig.IdOf(rig.Wolf)));

        Assert.AreEqual("Undo and redo are unavailable while the tool 'Paint' is working. Escape in the 3D view cancels it.", rig.Workspace.Undo.Bridge.UndoAsync().AsTask().Result.Message);
        work.End();
    }

    // The extension can keep the stroke itself, or what it began in its work, which remembers where it came from.
    [TestMethod]
    [DataRow("nothing", false)]
    [DataRow("stroke", false)]
    [DataRow("stroke", true)]
    [DataRow("timer", false)]
    [DataRow("timer", true)]
    public void AStrokeThatIsOver_KeepsNoClosedLevel(string kept, bool isCancelled)
    {
        using var rig = new LevelEditRig();
        (WeakReference level, object? holder) = DrawAndClose(rig, kept, isCancelled);

        for (int round = 0; round < 20 && level.IsAlive; round++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(20);
        }

        Assert.IsFalse(level.IsAlive);
        GC.KeepAlive(holder);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Level, object? Holder) DrawAndClose(LevelEditRig rig, string kept, bool isCancelled)
    {
        // The rig holds its own level.
        rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        Level level = rig.Level;
        var work = new GuidedStroke(rig, level.Rooms[0]);
        object? holder = null;

        Assert.AreEqual(LevelEditOutcomeKind.Applied, work.Apply(new AddObject(LevelObjectKind.Memo, rig.IdOf(level.Rooms[0]), new Vector3(2048.0f))).Kind);

        work.Do(() =>
        {
            holder = kept switch
            {
                "stroke" => work.Stroke,
                "timer" => new Timer(static _ => { }, null, Timeout.Infinite, Timeout.Infinite),
                _ => null
            };

            return Task.CompletedTask;
        });

        if (isCancelled)
            work.Strokes.Cancel(work.Stroke);

        work.End();
        rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        return (new WeakReference(level), holder);
    }

    private static void RedoAll(EditorUndoManager undo)
    {
        while (undo.RedoPossible)
            undo.Redo();
    }

    private static (string? Undo, string? Redo, bool CanUndo, bool CanRedo) GetHistory(EditorUndoManager undo)
        => (undo.Bridge.NextUndoDescription, undo.Bridge.NextRedoDescription, undo.UndoPossible, undo.RedoPossible);

    private string Save(LevelEditRig rig)
    {
        foreach (Room room in rig.Level.ExistingRooms)
            ((List<PositionBasedObjectInstance>)s_objects.GetValue(room)!).Sort((left, right) => GetNumber(left).CompareTo(GetNumber(right)));

        return rig.Save();
    }

    private int GetNumber(object instance)
        => (int)_order.GetValue(instance, _ => ++_seen);

    private static LevelChange[] CreateEdit(LevelEditRig rig, Random random)
    {
        Room[] rooms = [.. rig.Level.ExistingRooms];
        PositionBasedObjectInstance[] objects = [.. rooms.SelectMany(static room => room.Objects).OrderBy(_ => random.Next())];
        List<LevelChange> changes = [];

        foreach (PositionBasedObjectInstance instance in objects.Take(random.Next(1, 5)))
        {
            changes.Add(random.Next(3) switch
            {
                0 => new DeleteObject(rig.IdOf(instance)),
                1 => new ChangeObject(rig.IdOf(instance)) { Position = CreatePlace(random), Room = random.Next(2) == 0 ? rig.IdOf(GetAny(rooms, random)) : null },
                _ => CreateChange(rig, instance, random)
            });
        }

        for (int count = random.Next(3); count > 0; count--)
            changes.Add(CreateAddition(rig, rig.IdOf(GetAny(rooms, random)), random));

        if (random.Next(3) == 0)
            changes.Add(new ChangeRoom(rig.IdOf(GetAny(rooms, random))) { Name = "Room" + random.Next(1000), Tags = random.Next(2) == 0 ? ["tag" + random.Next(9)] : null });

        return [.. changes];
    }

    private static ChangeObject CreateChange(LevelEditRig rig, PositionBasedObjectInstance instance, Random random)
    {
        var change = new ChangeObject(rig.IdOf(instance));

        return instance switch
        {
            LightInstance => change with { Color = new Vector3(random.NextSingle()), RotationY = random.Next(360) },
            MemoInstance => change with { Text = "Text " + random.Next(100) },
            MoveableInstance when rig.Level.IsTombEngine => change with { LuaName = "name" + random.Next(100000), RotationY = random.Next(360) },
            MoveableInstance => change with { Ocb = random.Next(100), RotationY = random.Next(360) },
            StaticInstance => change with { RotationY = random.Next(360) },
            _ => change with { Position = CreatePlace(random) }
        };
    }

    private static AddObject CreateAddition(LevelEditRig rig, RoomId room, Random random)
    {
        Vector3 place = CreatePlace(random);

        return random.Next(6) switch
        {
            0 => new AddObject(LevelObjectKind.Memo, room, place) { Text = "new" },
            1 => new AddObject(LevelObjectKind.Light, room, place) { Type = random.Next(2) == 0 ? "Point" : "Sun" },
            2 => new AddObject(LevelObjectKind.Moveable, room, place) { Slot = new WadSlot(WadObjectKind.Moveable, LevelEditRig.WolfSlot) },
            3 => new AddObject(LevelObjectKind.Static, room, place) { Slot = new WadSlot(WadObjectKind.Static, LevelEditRig.BushSlot) },
            4 => new AddObject(LevelObjectKind.Sink, room, place),
            _ => new AddObject(rig.Level.IsTombEngine ? LevelObjectKind.Volume : LevelObjectKind.Camera, room, place)
        };
    }

    private static Vector3 CreatePlace(Random random)
        => new(random.Next(9000), random.Next(500), random.Next(9000));

    private static Room GetAny(Room[] rooms, Random random)
        => rooms[random.Next(rooms.Length)];

    /// <summary>A stroke whose tool does what the test says, one thing after the other.</summary>
    private sealed class GuidedStroke
    {
        private readonly Channel<(Func<Task> Work, TaskCompletionSource Done)> _work = Channel.CreateUnbounded<(Func<Task>, TaskCompletionSource)>();
        private readonly LevelEditRig _rig;

        /// <summary>Begins the stroke.</summary>
        /// <param name="rig">The level.</param>
        /// <param name="room">The room that is pressed, or <see langword="null"/> for the hall.</param>
        public GuidedStroke(LevelEditRig rig, Room? room = null)
        {
            _rig = rig;
            Strokes = rig.Services.GetRequiredService<ToolStrokes>();
            Stroke = Strokes.Begin(new ExtensionTool("Test", new LevelTool("Paint", "Paint", WorkAsync)), null, new ToolPoint { Room = rig.IdOf(room ?? rig.Hall), Position = default, PositionInRoom = default, SectorX = 1, SectorZ = 1 });
        }

        public ToolStrokes Strokes { get; }

        public RunningStroke Stroke { get; }

        public LevelEditOutcome Apply(params LevelChange[] changes)
        {
            LevelEditOutcome? outcome = null;

            Do(async () => outcome = await _rig.Edits.ApplyAsync(new LevelEdit("Part", changes)));

            return outcome!;
        }

        public void Do(Func<Task> work)
        {
            var done = new TaskCompletionSource();

            _work.Writer.TryWrite((work, done));
            done.Task.WaitAsync(TimeSpan.FromMilliseconds(Patience)).GetAwaiter().GetResult();
        }

        /// <summary>Ends the work, also of a cancelled stroke, and waits until the history has its step.</summary>
        /// <param name="failure">What the tool fails with, or <see langword="null"/>. The step may not be open then.</param>
        public void End(Exception? failure = null)
        {
            LegacyUndoBridge bridge = _rig.Workspace.Undo.Bridge;
            bool isStepOpen = Stroke.Step is { IsOpen: true, HasChanges: true };
            var recorded = new TaskCompletionSource();

            // Without a UI thread the stroke ends on the thread of its tool, where it is no longer working a moment before its step is recorded.
            bridge.StackChanged += NoteStep;
            _work.Writer.TryComplete(failure);
            Assert.IsTrue(SpinWait.SpinUntil(() => !Strokes.IsWorking && (!isStepOpen || recorded.Task.IsCompleted), Patience));
            bridge.StackChanged -= NoteStep;

            void NoteStep(object? sender, EventArgs arguments)
                => recorded.TrySetResult();
        }

        private async Task WorkAsync(ToolStroke stroke)
        {
            await foreach ((Func<Task> work, TaskCompletionSource done) in _work.Reader.ReadAllAsync())
            {
                await work();
                done.SetResult();
            }
        }
    }
}
