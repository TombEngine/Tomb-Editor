using System.Numerics;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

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

        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);
        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomInteractiveCommands>().Duplicate());

        // After the last redo the copy is in the free slot; the undo frees the slot and selects the original again.
        var copy = scenario.Level.Rooms[4];

        Assert.IsNotNull(copy);
        Assert.AreEqual("Room 1 (copy)", copy.Name);

        scenario.Workspace.Undo.Undo();

        Assert.IsNull(scenario.Level.Rooms[4]);
        Assert.AreSame(scenario.Room1, scenario.Workspace.Selection.Room);

        scenario.Workspace.Undo.Redo();

        Assert.AreSame(copy, scenario.Level.Rooms[4]);
    }

    [TestMethod]
    public void DuplicateRoomUndoFreesTheScriptIdsOfTheCopy()
    {
        using var scenario = new RoomStructureScenario();
        var idsBefore = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);
        scenario.Workspace.Get<RoomInteractiveCommands>().Duplicate();

        var idsAfter = Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null);

        Assert.IsTrue(idsAfter > idsBefore, "The copy did not take a script ID.");

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(idsBefore, Enumerable.Range(0, scenario.Level.GlobalScriptingIdsTable.Length).Count(index => scenario.Level.GlobalScriptingIdsTable[index] is not null));
    }

    [TestMethod]
    public void AddPortalUndoAndRedoConverge()
    {
        using var workspace = Workspace.Create(TRVersion.Game.TRNG);
        var level = workspace.Level;
        var lower = level.Rooms[0];
        var upper = new Room(level, 8, 8, Vector3.Zero, "Upper") { Position = new VectorInt3(4, 3072, 4) };

        level.Rooms[1] = upper;
        workspace.Selection.SelectRooms([lower]);

        var before = LevelFingerprint.Of(level);

        // The command that the menu runs: the core, which has one candidate here and so needs no destination.
        workspace.Get<AgentSectorServices>().AddPortal(new AddPortalArguments(0, new SectorRect(5, 5, 6, 6)));

        var after = LevelFingerprint.Of(level);

        Assert.AreNotEqual(before, after, "The portal was not added.");
        Assert.IsTrue(workspace.Undo.UndoPossible);

        for (int round = 0; round < 2; round++)
        {
            workspace.Undo.Undo();
            Assert.AreEqual(before, LevelFingerprint.Of(level), $"Undo (round {round + 1}) did not remove the portal.");
            Assert.IsFalse(workspace.Undo.UndoPossible);
            Assert.IsTrue(workspace.Undo.RedoPossible, "There is nothing to redo.");

            workspace.Undo.Redo();
            Assert.AreEqual(after, LevelFingerprint.Of(level), $"Redo (round {round + 1}) did not add the portal again.");
        }

        Assert.IsTrue(lower.Portals.Any(portal => portal.AdjoiningRoom == upper));
        Assert.IsTrue(upper.Portals.Any(portal => portal.AdjoiningRoom == lower));
    }

    [TestMethod]
    public void AWallKeepsItsExtraSplitsAndTheirTexturesWhenAPortalOpensIt()
    {
        const int wallX = 7;
        const int wallZ = 3;

        using var workspace = Workspace.Create(TRVersion.Game.TombEngine);
        var level = workspace.Level;
        var room = new Room(level, 8, 8, Vector3.Zero, "Room");
        var behind = new Room(level, 8, 8, Vector3.Zero, "Behind") { Position = new VectorInt3(6, 0, 0) };
        var wall = room.Sectors[wallX, wallZ];
        var texture = new TextureArea { Texture = new LevelTexture(), TexCoord1 = new Vector2(64, 0), TexCoord2 = new Vector2(64, 64) };

        level.Rooms[0] = room;
        level.Rooms[1] = behind;
        behind.Sectors[1, wallZ].Floor.SetHeight(1024);
        wall.Floor.SetHeight(1024);
        wall.ExtraFloorSplits.Add(new SectorSplit(512));
        wall.ExtraCeilingSplits.Add(new SectorSplit(2816));
        wall.SetFaceTexture(SectorFace.Wall_NegativeX_Floor2, texture);
        workspace.Selection.SelectRooms([room]);

        workspace.Get<AgentSectorServices>().AddPortal(new AddPortalArguments(0, new SectorRect(wallX, wallZ, wallX, wallZ)));

        Assert.IsNotNull(wall.WallPortal, "The portal was not added.");
        Assert.AreEqual(512, wall.ExtraFloorSplits.Single().Max);
        Assert.AreEqual(2816, wall.ExtraCeilingSplits.Single().Max);
        Assert.AreEqual(texture, wall.GetFaceTexture(SectorFace.Wall_NegativeX_Floor2));

        workspace.Undo.Undo();
        Assert.IsNull(room.Sectors[wallX, wallZ].WallPortal);
        Assert.AreEqual(512, room.Sectors[wallX, wallZ].ExtraFloorSplits.Single().Max);
    }

    [TestMethod]
    public void NewRoomUpUndoAndRedoConverge()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(5, 5) };

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.Ceiling, false, Room.DefaultHeight));

        var created = scenario.Level.Rooms[4];

        Assert.IsNotNull(created);

        scenario.Workspace.Undo.Undo();
        scenario.Workspace.Undo.Redo();

        Assert.AreSame(created, scenario.Level.Rooms[4]);
        Assert.IsTrue(scenario.Room1.Portals.Any(portal => portal.AdjoiningRoom == created));
    }

    [TestMethod]
    public void NewRoomLeftThatDoesNotTouchTheWestWallChangesNothing()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(5, 5), End = new VectorInt2(6, 6) };
        var before = scenario.Fingerprint;
        var unsavedBefore = scenario.Workspace.Document.HasUnsavedChanges;
        var events = new List<string>();

        scenario.Workspace.Hear(eventObject => events.Add(eventObject.GetType().Name));

        Assert.IsTrue(CommandRefusedException.ReportOn(scenario.Workspace.Get<INotificationService>(), () => scenario.Workspace.Get<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.WallNegativeX, false, 12)));
        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.AreEqual(unsavedBefore, scenario.Workspace.Document.HasUnsavedChanges);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
        CollectionAssert.DoesNotContain(events, nameof(RoomGeometryChangedMessage));
        CollectionAssert.DoesNotContain(events, nameof(RoomListChangedMessage));
    }

    [TestMethod]
    public void ANewRoom_ComesBackWithRedo()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<NewRooms>().Make(5));

        Room? room = scenario.Level.Rooms[5];

        scenario.Workspace.Undo.Undo();
        scenario.Workspace.Undo.Redo();

        Assert.IsNotNull(room);
        Assert.AreSame(room, scenario.Level.Rooms[5]);
        Assert.AreSame(room, scenario.Workspace.Selection.Room);
    }

    [TestMethod]
    public void PastedRooms_AreOneStep()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Selection.SelectRooms([scenario.Room1, scenario.Room2]);

        var clipboard = scenario.Workspace.Get<LevelClipboard>().CopyRooms();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<LevelClipboard>().AddRooms(clipboard, new VectorInt2(0, 60)));
        Assert.AreEqual(6, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void NewRoomUpWithAFlattenedParentAreaIsOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var selection = new SectorSelection { Start = new VectorInt2(3, 3), End = new VectorInt2(5, 5) };

        scenario.Room1.Sectors[4, 4].Ceiling.XnZp += 256;

        scenario.AssertRoundTrip(() =>
            scenario.Workspace.Get<AdjoiningRooms>().Make(scenario.Room1, selection, PortalDirection.Ceiling, false, Room.DefaultHeight, flattenArea: true));
    }
}
