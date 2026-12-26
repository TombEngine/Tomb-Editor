using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Commands that create a room or a portal: each is one structure step, so undo, redo and undo again converge, and the redo
/// brings back the very same room and portal instances.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RoomStructureStepUndoTests
{
    [TestMethod]
    public void DuplicateRoomUndoRemovesTheCopyAndRedoBringsItBack()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.SelectedRooms = [scenario.Room1];
        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomInteractiveCommands>().Duplicate());

        // After the last redo the copy is in the free slot; the undo frees the slot and selects the original again.
        var copy = scenario.Level.Rooms[4];

        Assert.IsNotNull(copy);
        Assert.AreEqual("Room 1 (copy)", copy.Name);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(scenario.Level.Rooms[4]);
        Assert.AreSame(scenario.Room1, scenario.Editor.SelectedRoom);

        scenario.Editor.UndoManager.Redo();

        Assert.AreSame(copy, scenario.Level.Rooms[4]);
    }

    [TestMethod]
    public void DuplicateRoomUndoFreesTheScriptIdsOfTheCopy()
    {
        using var scenario = new RoomStructureScenario();
        var idsBefore = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        scenario.Editor.SelectedRooms = [scenario.Room1];
        scenario.Editor.Service<RoomInteractiveCommands>().Duplicate();

        var idsAfter = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        Assert.IsTrue(idsAfter > idsBefore, "The copy did not take a script ID.");

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(idsBefore, Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null));
    }

    [TestMethod]
    public void AddPortalUndoAndRedoConverge()
    {
        using var editor = UndoTestSupport.CreateEditor(TRVersion.Game.TRNG);
        var level = editor.Level;
        var lower = level.Rooms[0];
        var upper = new Room(level, 8, 8, Vector3.Zero, "Upper") { Position = new VectorInt3(4, 3072, 4) };

        level.Rooms[1] = upper;
        editor.SelectedRooms = [lower];

        var before = LevelFingerprint.Of(level);

        // The command that the menu runs: the core, which has one candidate here and so needs no destination.
        editor.Service<AgentSectorServices>().AddPortal(new AddPortalArguments(0, new SectorRect(5, 5, 6, 6)));

        var after = LevelFingerprint.Of(level);

        Assert.AreNotEqual(before, after, "The portal was not added.");
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        for (int round = 0; round < 2; round++)
        {
            editor.UndoManager.Undo();
            Assert.AreEqual(before, LevelFingerprint.Of(level), $"Undo (round {round + 1}) did not remove the portal.");
            Assert.IsFalse(editor.UndoManager.UndoPossible);
            Assert.IsTrue(editor.UndoManager.RedoPossible, "There is nothing to redo.");

            editor.UndoManager.Redo();
            Assert.AreEqual(after, LevelFingerprint.Of(level), $"Redo (round {round + 1}) did not add the portal again.");
        }

        Assert.IsTrue(lower.Portals.Any(portal => portal.AdjoiningRoom == upper));
        Assert.IsTrue(upper.Portals.Any(portal => portal.AdjoiningRoom == lower));
    }

    [TestMethod]
    public void NewRoomUpUndoAndRedoConverge()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(5, 5) };

        scenario.AssertRoundTrip(() => scenario.Editor.Service<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.Ceiling, false, Room.DefaultHeight));

        var created = scenario.Level.Rooms[4];

        Assert.IsNotNull(created);

        scenario.Editor.UndoManager.Undo();
        scenario.Editor.UndoManager.Redo();

        Assert.AreSame(created, scenario.Level.Rooms[4]);
        Assert.IsTrue(scenario.Room1.Portals.Any(portal => portal.AdjoiningRoom == created));
    }

    [TestMethod]
    public void NewRoomLeftThatDoesNotTouchTheWestWallChangesNothing()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(5, 5), End = new VectorInt2(6, 6) };
        var before = scenario.Fingerprint;
        var unsavedBefore = scenario.Editor.HasUnsavedChanges;
        var events = new List<string>();

        scenario.Editor.EditorEventRaised += eventObject => events.Add(eventObject.GetType().Name);

        Assert.IsTrue(CommandRefusedException.ReportOn(scenario.Editor.Service<INotificationService>(), () => scenario.Editor.Service<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.WallNegativeX, false, 12)));
        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.AreEqual(unsavedBefore, scenario.Editor.HasUnsavedChanges);
        Assert.IsFalse(scenario.Editor.UndoManager.UndoPossible);
        CollectionAssert.DoesNotContain(events, nameof(Editor.RoomGeometryChangedEvent));
        CollectionAssert.DoesNotContain(events, nameof(Editor.RoomListChangedEvent));
    }

    [TestMethod]
    public void ANewRoom_ComesBackWithRedo()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<NewRooms>().Make(5));

        Room? room = scenario.Level.Rooms[5];

        scenario.Editor.UndoManager.Undo();
        scenario.Editor.UndoManager.Redo();

        Assert.IsNotNull(room);
        Assert.AreSame(room, scenario.Level.Rooms[5]);
        Assert.AreSame(room, scenario.Editor.SelectedRoom);
    }

    [TestMethod]
    public void PastedRooms_AreOneStep()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.SelectedRooms = [scenario.Room1, scenario.Room2];

        var clipboard = scenario.Editor.Service<LevelClipboard>().CopyRooms();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<LevelClipboard>().AddRooms(clipboard, new VectorInt2(0, 60)));
        Assert.AreEqual(6, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void NewRoomUpWithAFlattenedParentAreaIsOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(5, 5) };

        scenario.Room1.Sectors[4, 4].Ceiling.XnZp += 256;

        scenario.AssertRoundTrip(() =>
            scenario.Editor.Service<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.Ceiling, false, Room.DefaultHeight, flattenArea: true));
    }
}
