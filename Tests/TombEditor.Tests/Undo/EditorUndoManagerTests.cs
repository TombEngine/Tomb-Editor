using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using TestSupport;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombEditor.Undo;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The undo history as a service of a level session: what it announces, what ends with its session, and the services that it plays a step through.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditorUndoManagerTests
{
    [TestMethod]
    public void EveryStepIsAnnouncedOnce_WithWhatTheHistoryAllowsThen()
    {
        using var rig = new Rig();
        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        rig.Undo.PushRoomNameChanged(rig.Room);

        CollectionAssert.AreEqual(new[] { new UndoStackChangedMessage(true, false, true, false) }, announced);
    }

    [TestMethod]
    public void ABlockIsAnnouncedWhenItIsTakenAndWhenItEnds()
    {
        using var rig = new Rig();

        rig.Undo.PushRoomNameChanged(rig.Room);

        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        using (rig.Undo.BlockUndo("A window edits a copy."))
            Assert.IsFalse(rig.Undo.UndoPossible);

        CollectionAssert.AreEqual(new[] { false, true }, announced.Select(static message => message.UndoPossible).ToArray());
        Assert.IsTrue(rig.Undo.UndoPossible);
    }

    [TestMethod]
    public void EveryLevelHasAHistoryOfItsOwn_AndTheOneOfAClosedLevelDropsItsStepsAndAnnouncesNothing()
    {
        using var rig = new Rig();
        EditorUndoManager previous = rig.Undo;
        Room room = rig.Room;

        previous.PushRoomNameChanged(room);
        rig.Open(Level.CreateSimpleLevel());

        List<UndoStackChangedMessage> announced = rig.Record<UndoStackChangedMessage>();

        previous.PushRoomNameChanged(room);
        previous.Undo();

        Assert.AreNotSame(previous, rig.Undo);
        Assert.IsFalse(rig.Undo.UndoPossible);
        Assert.IsFalse(previous.UndoPossible);
        Assert.AreEqual(0, announced.Count);
    }

    [TestMethod]
    public void TheEmptyHistoryOfALevelThatReplacesAnother_IsAnnouncedBeforeTheLevel()
    {
        using var rig = new Rig();
        var messenger = rig.Service<IMessenger>();
        var heard = new List<string>();

        rig.Undo.PushRoomNameChanged(rig.Room);
        messenger.Register<List<string>, UndoStackChangedMessage>(heard, static (log, message) => log.Add("undo " + message.UndoPossible));
        messenger.Register<List<string>, LevelOpenedMessage>(heard, static (log, _) => log.Add("level"));
        rig.Open(Level.CreateSimpleLevel());

        CollectionAssert.AreEqual(new[] { "undo False", "level" }, heard);
    }

    [TestMethod]
    public void TheUndoOfADeletionSelectsTheObjectAgain_ThroughTheSelectionOfTheSession()
    {
        using var rig = new Rig();
        var sink = new SinkInstance();

        rig.Room.AddObject(rig.Undo.Level, sink);

        ObjectsDeletionUndoInstance deletion = ObjectsDeletionUndoInstance.Capture(rig.Undo, [sink])!;

        deletion.Delete();
        rig.Undo.Push(deletion);

        List<ObjectSelectionChangedMessage> selected = rig.Record<ObjectSelectionChangedMessage>();

        rig.Undo.Undo();

        Assert.AreSame(rig.Room, sink.Room);
        Assert.AreSame(sink, rig.Service<ISelectionService>().Object);
        CollectionAssert.AreEqual(new[] { new ObjectSelectionChangedMessage(null, sink) }, selected);
    }

    [TestMethod]
    public void AnUndoInTheLightingModeLightsTheRoom_BeforeItsPropertiesAreAnnounced()
    {
        using var rig = new Rig();
        Room room = rig.Room;
        bool? pendingWhenAnnounced = null;

        rig.Service<IMessenger>().Register<Room, RoomPropertiesChangedMessage>(room, (_, _) => pendingWhenAnnounced = room.PendingRelight);
        rig.Service<IModeService>().SwitchMode(EditorMode.Lighting);
        rig.Undo.PushRoomPropertiesChanged(room);
        room.Properties.AmbientLight = new Vector3(0.25f, 0.5f, 0.75f);
        room.InvalidateLighting();

        List<RoomsRelitMessage> announced = rig.Record<RoomsRelitMessage>();

        rig.Undo.Undo();

        Assert.AreEqual(false, pendingWhenAnnounced);
        CollectionAssert.AreEqual(new[] { room }, announced.Single().Rooms.ToArray());
    }

    [TestMethod]
    public void AnUndoThatRebuildsRoomsPausesThe3DView_UntilTheRoomsAreBuilt()
    {
        using var rig = new Rig();
        var window = new RecordingShellWindow();
        using IDisposable attachment = rig.Service<ShellCommands>().Attach(window);

        rig.Service<IMessenger>().Register<RecordingShellWindow, RoomGeometryChangedMessage>(window, static (recorder, _) => recorder.Requests.Add("room"));
        rig.Undo.PushGeometryChanged(rig.Room);
        rig.Undo.Undo();

        CollectionAssert.AreEqual(new[] { "suspend", "room", "resume" }, window.Requests);
    }

    [TestMethod]
    public void TheUndoAndTheRedoOfARoom_BringBackItsSectorsAndBuildItWithTheRoomsBehindItsPortals()
    {
        using var rig = new Rig();
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        int door = room.NumXSectors - 1;
        Room neighbor = level.Rooms[1] = new Room(level, 6, 6, Vector3.One, "Neighbor") { Position = room.Position + new VectorInt3(door - 1, 0, 0) };

        room.AddObject(level, new PortalInstance(new RectangleInt2(door, 2, door, 3), PortalDirection.WallPositiveX, neighbor));
        rig.Open(level);

        RoomRebuild rebuild = rig.Service<RoomRebuild>();

        rebuild.RebuildArea(room, room.LocalArea);

        Vector3[][] before = Shapes();

        rig.Undo.PushGeometryChanged(room);
        room.Sectors[door - 1, 2].Floor.SetHeight(2 * Level.FullClickHeight);
        rebuild.RebuildArea(room, room.LocalArea);

        Vector3[][] after = Shapes();
        List<RoomGeometryChangedMessage> announced = rig.Record<RoomGeometryChangedMessage>();

        AssertChanged(before[0], after[0]);
        AssertChanged(before[1], after[1]);

        rig.Undo.Undo();

        CollectionAssert.AreEqual(before[0], Shapes()[0]);
        CollectionAssert.AreEqual(before[1], Shapes()[1]);
        CollectionAssert.AreEqual(new[] { room, neighbor }, announced.Select(static message => message.Room).ToArray());

        rig.Undo.Redo();

        CollectionAssert.AreEqual(after[0], Shapes()[0]);
        CollectionAssert.AreEqual(after[1], Shapes()[1]);

        Vector3[][] Shapes()
            => [[.. room.Plain.Positions], [.. neighbor.Plain.Positions]];

        static void AssertChanged(Vector3[] first, Vector3[] second)
            => Assert.IsFalse(first.SequenceEqual(second), "The step must change both rooms, or the test shows nothing.");
    }

    // The history over the services of a session, without an editor.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;

        public Rig()
        {
            ISettings settings = TestSettings.Quiet();

            _services = new ServiceCollection().AddSingleton(settings).AddLocatedDialogServices().AddTombEditorState().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Open(Level.CreateSimpleLevel());
        }

        public EditorUndoManager Undo => Service<EditorUndoManager>();

        public Room Room => Service<ISelectionService>().Room!;

        public void Open(Level level)
            => _ = _services.GetRequiredService<ILevelOpener>().Open(level);

        public TService Service<TService>() where TService : notnull
            => _services.GetRequiredService<ILevelSessionHost>().Current!.Services.GetRequiredService<TService>();

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            _services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public void Dispose()
            => _services.Dispose();
    }
}
