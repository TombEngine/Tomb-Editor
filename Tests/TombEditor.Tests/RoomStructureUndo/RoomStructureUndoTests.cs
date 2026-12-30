using System.Numerics;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombLib;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.RoomStructureUndo;

[TestClass]
[DoNotParallelize]
public class RoomStructureUndoTests
{
    [TestMethod]
    [DataRow(1024)]
    [DataRow(-256)]
    public void ARoomMovedUpOrDownBesideRoomsThatStay_MovesBack(int height)
    {
        using var scenario = new RoomStructureScenario();

        VectorInt3 place = scenario.Room1.Position;

        scenario.Workspace.Get<RoomServices>().Move([scenario.Room1], new VectorInt3(0, height, 0));
        Assert.AreEqual(place + new VectorInt3(0, height, 0), scenario.Room1.Position);

        scenario.Workspace.Undo.Undo();
        Assert.AreEqual(place, scenario.Room1.Position);

        scenario.Workspace.Undo.Redo();
        Assert.AreEqual(place + new VectorInt3(0, height, 0), scenario.Room1.Position);
    }

    [TestMethod]
    public void DeleteRoomsUndoRestoresTheRoomsObjectsPortalsTriggersAndScriptIds()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomDeletion>().Delete([room1]));

        // After the last redo the room is gone again; one more undo brings it back with its selection.
        Assert.IsNull(scenario.Level.Rooms[1]);
        scenario.Workspace.Undo.Undo();
        Assert.AreSame(room1, scenario.Level.Rooms[1]);
        Assert.AreSame(room1, scenario.Workspace.Selection.Room);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.IsTrue(scenario.Room0.Triggers.Contains(scenario.TriggerInRoom0));
    }

    [TestMethod]
    public void DeleteRoomsUndoKeepsOlderEntriesValid()
    {
        using var scenario = new RoomStructureScenario();
        var camera = scenario.Camera;
        var originalPosition = camera.Position;

        scenario.Workspace.Undo.PushObjectTransformed(camera);
        camera.Position = new Vector3(4096.0f, 0.0f, 4096.0f);

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);

        scenario.Workspace.Undo.Undo(); // The deletion.
        scenario.Workspace.Undo.Undo(); // The camera move, which holds the camera and room instances.

        Assert.AreEqual(originalPosition, camera.Position);
        Assert.AreSame(scenario.Room1, camera.Room);
    }

    [TestMethod]
    public void DeleteRoomsOfTheLastRoomPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room0, scenario.Room1, scenario.Room2, scenario.Room3]);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
        Assert.IsNotNull(scenario.Level.Rooms[0]);
    }

    [TestMethod]
    public void UndoOfRoomCreationDoesNotPushAnEntry()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<NewRooms>().Make(5);
        scenario.Workspace.Undo.Undo();

        Assert.IsNull(scenario.Level.Rooms[5]);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AlternateRoomEnableUndoRemovesTheFlipRoomAndItsScriptIds()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<FlipRooms>().Make(room1, 2));

        Assert.IsNotNull(room1.AlternateRoom);
        Assert.AreEqual(2, room1.AlternateGroup);

        scenario.Workspace.Undo.Undo();

        Assert.IsNull(room1.AlternateRoom);
        Assert.AreEqual(-1, room1.AlternateGroup);
        Assert.AreEqual(4, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void AlternateRoomDisableUndoBringsBackTheSameFlipRoom()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.Workspace.Get<FlipRooms>().Make(room1, 2);
        scenario.Workspace.Undo.ClearAll();

        var flipRoom = room1.AlternateRoom ?? throw new InvalidOperationException("The flip room was not created.");
        scenario.Workspace.Selection.SelectRooms([flipRoom]);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<FlipRooms>().Delete(room1));

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(flipRoom, room1.AlternateRoom);
        Assert.AreSame(room1, flipRoom.AlternateBaseRoom);
        Assert.AreSame(flipRoom, scenario.Workspace.Selection.Room);
    }

    [TestMethod]
    public void AlternateRoomDisableOfARoomWithoutFlipPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<FlipRooms>().Delete(scenario.Room1);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void FlipRoomCreateAndDeleteUndoInOrder()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;
        var start = scenario.Fingerprint;

        scenario.Workspace.Get<FlipRooms>().Make(room1, 1);
        var flipRoom = room1.AlternateRoom ?? throw new InvalidOperationException("The flip room was not created.");
        var flipped = scenario.Fingerprint;

        scenario.Workspace.Get<FlipRooms>().Delete(room1);

        scenario.Workspace.Undo.Undo();
        Assert.AreEqual(flipped, scenario.Fingerprint);
        Assert.AreSame(flipRoom, room1.AlternateRoom);

        scenario.Workspace.Undo.Undo();
        Assert.AreEqual(start, scenario.Fingerprint);

        scenario.Workspace.Undo.Redo();
        Assert.AreEqual(flipped, scenario.Fingerprint);
        Assert.AreSame(flipRoom, room1.AlternateRoom);
    }

    [TestMethod]
    public void SplitSectorObjectOnSelectionUndoRestoresTheTriggerAndItsOrder()
    {
        using var scenario = new RoomStructureScenario();
        var trigger = scenario.TriggerInRoom1;
        var later = new TriggerInstance(new RectangleInt2(9, 9, 10, 9)) { TargetType = TriggerTargetType.FinishLevel };
        scenario.Room1.AddObject(scenario.Level, later);

        scenario.Workspace.Selection.SelectObject(trigger);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(9, 9), End = new VectorInt2(10, 9) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(trigger));

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(trigger, scenario.Workspace.Selection.Object);
        CollectionAssert.AreEqual(new[] { trigger, later }, scenario.Room1.Sectors[9, 9].Triggers);
        Assert.AreEqual(new RectangleInt2(8, 8, 11, 10), trigger.Area);
    }

    [TestMethod]
    public void SplitSectorObjectOnSelectionUndoRestoresPortalsOnBothSides()
    {
        using var scenario = new RoomStructureScenario();
        var portal = scenario.Room0.Portals.Single();
        var oppositePortal = scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0);

        scenario.Workspace.Selection.SelectRooms([scenario.Room0]);
        scenario.Workspace.Selection.SelectObject(portal);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(19, 5), End = new VectorInt2(19, 8) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(portal));

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(portal, scenario.Room0.Portals.Single());
        Assert.AreSame(oppositePortal, scenario.Room1.Portals.Single(candidate => candidate.AdjoiningRoom == scenario.Room0));
        Assert.AreEqual(new RectangleInt2(19, 1, 19, 18), portal.Area);
    }

    [TestMethod]
    [DataRow(9, 9, 10, 9, DisplayName = "A part of the trigger")]
    [DataRow(1, 1, 12, 12, DisplayName = "All of it")]
    public void SplitSectorObjectOnSelectionLeavesWhatExtensionsKeepWithOnePiece(int x0, int z0, int x1, int z1)
    {
        using var scenario = new RoomStructureScenario();
        var trigger = scenario.TriggerInRoom1;
        var reference = new ExtensionReference(trigger);

        scenario.Level.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("sample.notes", "Notes", 1, new byte[1]) { Objects = [reference] });
        scenario.Workspace.Selection.SelectObject(trigger);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(x0, z0), End = new VectorInt2(x1, z1) });
        scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(trigger);

        ObjectInstance? found = Find();

        Assert.AreNotSame(trigger, found);
        Assert.AreSame(scenario.Room1, found?.Room);

        // The other pieces are other triggers.
        scenario.Room1.RemoveObject(scenario.Level, found!);
        Assert.IsNull(Find());

        scenario.Room1.AddObject(scenario.Level, found!);
        scenario.Workspace.Undo.Undo();
        Assert.AreSame(trigger, Find());

        ObjectInstance? Find()
            => scenario.Level.ExtensionParts.Find("sample.notes")?.Objects.Single().Find<ObjectInstance>(scenario.Level.ExistingRooms.SelectMany(static room => room.AnyObjects).Contains);
    }

    [TestMethod]
    [DataRow(LastSelectionType.Sector)]
    [DataRow(LastSelectionType.SpatialObject)]
    [DataRow(LastSelectionType.ObjectAfterSector)]
    public void UndoRestoresWhatWasSelectedLast(LastSelectionType lastKind)
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;
        ObjectInstance instance = lastKind == LastSelectionType.ObjectAfterSector ? scenario.TriggerInRoom1 : scenario.Camera;

        selection.SelectObject(instance);
        selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });

        if (lastKind != LastSelectionType.Sector)
            selection.SelectObject(instance);

        Assert.AreEqual(lastKind, selection.LastKind);
        SectorSelection sectors = selection.Sectors;

        Run(() =>
        {
            // Something else is selected when the step is undone.
            selection.SelectObject(scenario.Light);
            selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 2) });
        });

        // Nothing else is selected.
        Run(static () => { });

        void Run(Action selectOther)
        {
            using (var undo = new RoomStructureUndoInstance(scenario.Workspace.Undo, [scenario.Room1]))
            {
                scenario.Room1.Sectors[5, 5].Floor.XnZn += 256;
                undo.Push();
            }

            selectOther();
            scenario.Workspace.Undo.Undo();

            Assert.AreSame(instance, selection.Object);
            Assert.AreEqual(sectors, selection.Sectors);
            Assert.AreEqual(lastKind, selection.LastKind);
        }
    }

    [TestMethod]
    [DataRow(false, false, DisplayName = "A camera, flip room")]
    [DataRow(true, false, DisplayName = "A trigger, flip room")]
    [DataRow(false, true, DisplayName = "A camera, crop")]
    [DataRow(true, true, DisplayName = "A trigger, crop")]
    public void AnObjectPickedAfterTheStepIsNotSelectedLast_WhenTheOneBeforeTheStepWasDeleted(bool isTrigger, bool isCrop)
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;
        ObjectInstance deleted = isTrigger ? scenario.TriggerInRoom1 : scenario.Camera;
        var sectors = new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) };

        selection.SelectSectors(sectors);
        selection.SelectObject(deleted);
        scenario.Room1.RemoveObject(scenario.Level, deleted);
        scenario.Workspace.Document.AnnounceObjectChange(deleted, ObjectChangeType.Remove, scenario.Room1);
        Assert.IsNull(selection.Object);

        if (isCrop)
            scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(2, 2, 14, 14), false);
        else
            scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);

        selection.SelectObject(scenario.Light);
        LastSelectionType afterStep = selection.LastKind;

        scenario.Workspace.Undo.Undo();
        Assert.AreEqual(sectors, selection.Sectors);
        Assert.AreEqual(LastSelectionType.Sector, selection.LastKind);

        // The redo brings back the light, which was selected last when the step was undone.
        scenario.Workspace.Undo.Redo();
        Assert.AreSame(scenario.Light, selection.Object);
        Assert.AreEqual(afterStep, selection.LastKind);
    }

    [TestMethod]
    public void SectorsSelectedAfterTheStepStaySelectedLast_WhenNothingWasSelectedBeforeIt()
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;

        selection.SelectObject(scenario.Camera);
        selection.SelectObject(null);
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        selection.SelectObject(scenario.Light);
        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) });

        scenario.Workspace.Undo.Undo();
        Assert.AreEqual(LastSelectionType.Sector, selection.LastKind);
    }

    [TestMethod]
    public void AnObjectPickedAfterTheStepIsNotSelectedLast_WhenTheOneOfTheStepIsGone()
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;
        var sectors = new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) };

        // The step does not touch this room, so its undo does not bring back the camera.
        Room apart = scenario.Level.Rooms[4] = new Room(scenario.Level, 6, 6, Vector3.One, "Apart") { WorldPos = new VectorInt3(0, 0, 102400) };
        var camera = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f) };
        apart.AddObject(scenario.Level, camera);

        selection.SelectSectors(sectors);
        selection.SelectObject(camera);
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);

        apart.RemoveObject(scenario.Level, camera);
        scenario.Workspace.Document.AnnounceObjectChange(camera, ObjectChangeType.Remove, apart);
        selection.SelectObject(scenario.Light);

        scenario.Workspace.Undo.Undo();
        Assert.IsNull(camera.Room);
        Assert.AreEqual(sectors, selection.Sectors);
        Assert.AreEqual(LastSelectionType.Sector, selection.LastKind);
    }

    [TestMethod]
    public void AGroupThatStaysSelectedIsStillSelectedLastAfterTheUndo()
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;

        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) });
        selection.SelectObjects([scenario.Camera, scenario.Light]);
        ObjectInstance? group = selection.Object;

        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        scenario.Workspace.Undo.Undo();

        Assert.AreSame(group, selection.Object);
        Assert.AreEqual(LastSelectionType.SpatialObject, selection.LastKind);
    }

    [TestMethod]
    public void AGroupWithAnObjectPickedBesideItAfterTheStepIsStillSelectedLastAfterTheUndo()
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(6, 6) };
        scenario.Room1.AddObject(scenario.Level, ghostBlock);

        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) });
        selection.SelectObjects([scenario.Camera, scenario.Light]);

        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        selection.SelectObjects([.. selection.GetSingleObjects(), ghostBlock]);
        Assert.AreEqual(3, selection.GetSingleObjects().Count);

        scenario.Workspace.Undo.Undo();
        CollectionAssert.IsSubsetOf(new ObjectInstance[] { scenario.Camera, scenario.Light }, selection.GetSingleObjects().ToList());
        Assert.AreEqual(LastSelectionType.SpatialObject, selection.LastKind);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public void WhatIsLeftOfAGroupIsStillSelectedLastAfterTheUndoOfASplit(int staying)
    {
        using var scenario = new RoomStructureScenario();
        ISelectionService selection = scenario.Workspace.Selection;
        var cameras = Enumerable.Range(0, staying).Select(static index => new CameraInstance { Position = new Vector3(2560.0f + (index * 1024.0f), 0.0f, 15872.0f) }).ToList();

        foreach (CameraInstance camera in cameras)
            scenario.Room1.AddObject(scenario.Level, camera);

        selection.SelectSectors(new SectorSelection { Region = new RectangleInt2(4, 4, 12, 12) });
        selection.SelectObjects([.. cameras, scenario.Light]);

        scenario.Workspace.Get<RoomSplitting>().Split(scenario.Room1, new RectangleInt2(4, 4, 7, 7));
        Assert.AreNotSame(scenario.Room1, scenario.Light.Room, "The split takes one object of the group along.");
        scenario.Workspace.Undo.Undo();

        CollectionAssert.IsSubsetOf(cameras, selection.GetSingleObjects().ToList());
        Assert.AreEqual(LastSelectionType.SpatialObject, selection.LastKind);
    }

    [TestMethod]
    public void SplitSectorObjectOnSelectionWithoutOverlapPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Selection.SelectObject(scenario.TriggerInRoom1);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(3, 3) });

        scenario.Workspace.Get<ObjectInteractiveCommands>().SplitOnSelection(scenario.TriggerInRoom1);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void SplitRoomUndoRemovesTheSplitRoomAndRestoresObjectsAndPortals()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomInteractiveCommands>().Split(null));

        Assert.AreEqual(5, scenario.Level.ExistingRooms.Count);

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(4, scenario.Level.ExistingRooms.Count);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.AreSame(scenario.Room1, scenario.Camera.Room);
    }

    [TestMethod]
    public void SplitRoomAlongAnEdgeUndoRestoresTheOriginalSize()
    {
        using var scenario = new RoomStructureScenario();
        var size = scenario.Room1.SectorSize;
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(0, 0), End = new VectorInt2(18, 6) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomInteractiveCommands>().Split(null));

        Assert.AreNotEqual(size, scenario.Room1.SectorSize);

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(size, scenario.Room1.SectorSize);
    }

    [TestMethod]
    public void SplitRoomWithAFlipRoomUndoRemovesBothSplitRooms()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        scenario.Workspace.Undo.ClearAll();
        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomInteractiveCommands>().Split(null));

        Assert.AreEqual(7, scenario.Level.ExistingRooms.Count);

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(5, scenario.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void SplitRoomWithoutASectorSelectionPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<RoomInteractiveCommands>().Split(null);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void CropRoomUndoRestoresTheSectorsObjectsAndPortalsThatTheCropRemoved()
    {
        using var scenario = new RoomStructureScenario();
        var size = scenario.Room1.SectorSize;
        var camera = scenario.Camera;
        var position = camera.Position;

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(2, 2, 15, 15), true));

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(size, scenario.Room1.SectorSize);
        Assert.AreEqual(position, camera.Position);
        Assert.AreEqual(2, scenario.Room1.Portals.Count());
    }

    [TestMethod]
    public void CropRoomWithAFlipRoomUndoRestoresBothRooms()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        scenario.Workspace.Undo.ClearAll();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(2, 2, 15, 15), false));
    }

    [TestMethod]
    public void MergeRoomsHorizontallyUndoBringsBackTheMergedRooms()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));

        Assert.IsNotNull(scenario.Level.Rooms[1]);
        Assert.IsNull(scenario.Level.Rooms[2]);

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.Room2, scenario.Level.Rooms[2]);
        Assert.AreSame(scenario.FarCamera, scenario.Level.GlobalScriptingIdsTable[9]);
        Assert.AreSame(scenario.Room2, scenario.FarCamera.Room);
    }

    [TestMethod]
    public void MergeRoomsHorizontallyWithFlipRoomsUndoRestoresAllRooms()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room2, 2);
        scenario.Workspace.Undo.ClearAll();

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));
    }

    [TestMethod]
    public void MergeRoomsHorizontallyOfOneRoomPushesNothing()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<RoomStructureCommands>().Merge([scenario.Room1], null);

        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void TransformRoomsUndoPutsTheOriginalRoomInstancesBackIntoTheirSlots()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectRooms([scenario.Room0, scenario.Room1, scenario.Room2]);
        var rotation = new RectTransformation { QuadrantRotation = 1 };

        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Workspace.Get<RoomTransforms>().Transform(scenario.Workspace.Selection.Rooms, rotation, _ => false)));

        Assert.AreNotSame(scenario.Room1, scenario.Level.Rooms[1]);

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.Room1, scenario.Level.Rooms[1]);
        Assert.AreSame(scenario.Room1, scenario.Camera.Room);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        CollectionAssert.AreEqual(new[] { scenario.Room0, scenario.Room1, scenario.Room2 }, scenario.Workspace.Selection.Rooms.ToArray());
    }

    [TestMethod]
    public void TransformRoomsMirrorWithFlipRoomsUndoRestoresBothVersions()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room1, 1);
        scenario.Workspace.Undo.ClearAll();
        scenario.Workspace.Selection.SelectRooms([scenario.Room0, scenario.Room1, scenario.Room2]);
        var mirror = new RectTransformation { MirrorX = true };

        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Workspace.Get<RoomTransforms>().Transform(scenario.Workspace.Selection.Rooms, mirror, _ => false)));
    }

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 0)]
    public void TransformRoomsKeepsTheNamesAndTheFlipGroupOfAPair(bool mirror, int quarters)
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Get<FlipRooms>().Make(scenario.Room3, 5);
        scenario.Workspace.Undo.ClearAll();
        var transformation = new RectTransformation { MirrorX = mirror, QuadrantRotation = quarters };

        // Only the flip room is named, and its room turns with it.
        Room flipRoom = scenario.Room3.AlternateRoom!;
        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Workspace.Get<RoomTransforms>().Transform([flipRoom], transformation, _ => false)));

        Room turned = scenario.Level.Rooms[3]!;
        Assert.AreNotSame(scenario.Room3, turned);
        Assert.AreEqual(("Room 3", (short)5), (turned.Name, turned.AlternateGroup));
        Assert.AreEqual((flipRoom.Name, (short)5), (turned.AlternateRoom!.Name, turned.AlternateRoom.AlternateGroup));
        Assert.AreSame(turned, turned.AlternateRoom.AlternateBaseRoom);

        // A room without a flip room has no group.
        IReadOnlyList<Room>? single = scenario.Workspace.Get<RoomTransforms>().Transform([scenario.Room1], transformation, _ => true);
        Assert.AreEqual(("Room 1", (short)-1), (single![0].Name, single[0].AlternateGroup));
    }

    [TestMethod]
    public void TransformRoomsUndoRestoresPortalsToRoomsOutsideTheSelection()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);
        var rotation = new RectTransformation { QuadrantRotation = -1 };
        var portalInRoom0 = scenario.Room0.Portals.Single();
        var portalInRoom2 = scenario.Room2.Portals.Single();

        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Workspace.Get<RoomTransforms>().Transform(scenario.Workspace.Selection.Rooms, rotation, _ => true)));

        Assert.IsFalse(scenario.Room0.Portals.Any());

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(portalInRoom0, scenario.Room0.Portals.Single());
        Assert.AreSame(portalInRoom2, scenario.Room2.Portals.Single());
    }

    [TestMethod]
    public void TransformRoomsDeclinedByTheUserChangesAndPushesNothing()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);
        var before = scenario.Fingerprint;

        var result = scenario.Workspace.Get<RoomTransforms>().Transform(scenario.Workspace.Selection.Rooms, new RectTransformation { QuadrantRotation = 1 }, _ => false);

        Assert.IsNull(result);
        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    // Script IDs and Lua names.

    [TestMethod]
    public void UndoIsRefusedWhenAnObjectOutsideTookOverAScriptIdOfADeletedObject()
    {
        using var scenario = new RoomStructureScenario();
        var outsideRoom = scenario.AddForeignRoom(9);
        var outsider = new CameraInstance { Position = new Vector3(1024.0f, 0.0f, 1024.0f) };
        outsideRoom.AddObject(scenario.Level, outsider);

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);
        Assert.IsNull(scenario.Level.GlobalScriptingIdsTable[7]);

        // The trigger window allocates a free ID without an undo entry of its own.
        outsider.ScriptId = 7;
        var before = scenario.Fingerprint;

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsNull(scenario.Level.Rooms[1]);
        Assert.AreSame(outsider, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void UndoIsRefusedWhenAnObjectOutsideTookOverTheLuaNameOfADeletedObject()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        scenario.Camera.LuaName = "lookout";
        var outsideRoom = scenario.AddForeignRoom(9);
        var outsider = new CameraInstance { Position = new Vector3(1024.0f, 0.0f, 1024.0f) };
        outsideRoom.AddObject(scenario.Level, outsider);

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);
        outsider.LuaName = "lookout";
        var before = scenario.Fingerprint;

        scenario.Workspace.Undo.Undo();

        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.IsNull(scenario.Level.Rooms[1]);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void UndoWorksWhenAnObjectOutsideTookADifferentScriptIdAndLuaName()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        scenario.Camera.LuaName = "lookout";
        var outsideRoom = scenario.AddForeignRoom(9);
        var outsider = new CameraInstance { Position = new Vector3(1024.0f, 0.0f, 1024.0f) };
        outsideRoom.AddObject(scenario.Level, outsider);

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);
        outsider.ScriptId = 12;
        outsider.LuaName = "other";

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.Room1, scenario.Level.Rooms[1]);
        Assert.AreSame(scenario.Camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.AreSame(outsider, scenario.Level.GlobalScriptingIdsTable[12]);
    }

    // Room slots.

    [TestMethod]
    public void UndoOfADeleteIsRefusedWhenARoomWasPastedIntoTheFreedSlot()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);
        var pasted = scenario.AddForeignRoom(1);
        var before = scenario.Fingerprint;

        scenario.Workspace.Undo.Undo();

        // The room number matters to scripts, so the room is not moved to another slot. The step is refused and the pasted room stays.
        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.AreSame(pasted, scenario.Level.Rooms[1]);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void RoomsPastedAfterASplitSurviveTheUndoAndTheRedo()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });
        var before = scenario.Fingerprint;

        scenario.Workspace.Get<RoomInteractiveCommands>().Split(null);
        var pasted = scenario.AddForeignRoom(9);

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(pasted, scenario.Level.Rooms[9]);
        Assert.IsNull(scenario.Level.Rooms[4]);

        scenario.Level.Rooms[9] = null;
        Assert.AreEqual(before, scenario.Fingerprint);
        scenario.Level.Rooms[9] = pasted;

        scenario.Workspace.Undo.Redo();

        Assert.AreSame(pasted, scenario.Level.Rooms[9]);
        Assert.IsNotNull(scenario.Level.Rooms[4]);
    }

    // Rooms that are not primary.

    [TestMethod]
    public void EditsToANeighborWithoutUndoSurviveTheUndoOfADelete()
    {
        using var scenario = new RoomStructureScenario();
        var neighbor = scenario.Room0;

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);

        neighbor.Sectors[7, 7].Floor.XnZn = 512;
        neighbor.Sectors[7, 7].SetFaceTexture(SectorFace.Wall_PositiveZ_QA, TombLib.Utils.TextureArea.Invisible);
        neighbor.Sectors[8, 8].Type = SectorType.Wall;

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.Room1, scenario.Level.Rooms[1]);
        Assert.AreEqual(512, neighbor.Sectors[7, 7].Floor.XnZn);
        Assert.IsTrue(neighbor.Sectors[7, 7].GetFaceTexture(SectorFace.Wall_PositiveZ_QA).TextureIsInvisible);
        Assert.AreEqual(SectorType.Wall, neighbor.Sectors[8, 8].Type);
        Assert.AreSame(scenario.TriggerInRoom0, neighbor.Sectors[5, 5].Triggers.Single());
        Assert.AreEqual(1, neighbor.Portals.Count());
    }

    // The closure: flip rooms of neighbors and rooms that are reached only through triggers.

    [TestMethod]
    public void DeleteRoomsUndoRestoresTheFlipRoomOfANeighbor()
    {
        using var scenario = new RoomStructureScenario();
        scenario.AddFlipRoomWithoutTriggers(scenario.Room0);
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomDeletion>().Delete([room1]));
    }

    [TestMethod]
    public void CropRoomUndoRestoresTheFlipRoomOfANeighbor()
    {
        using var scenario = new RoomStructureScenario();
        scenario.AddFlipRoomWithoutTriggers(scenario.Room0);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomCropping>().Crop(scenario.Room1, new RectangleInt2(2, 2, 15, 15), true));
    }

    [TestMethod]
    public void TransformRoomsUndoRestoresTheFlipRoomOfANeighbor()
    {
        using var scenario = new RoomStructureScenario();
        scenario.AddFlipRoomWithoutTriggers(scenario.Room0);
        scenario.Workspace.Selection.SelectRooms([scenario.Room1]);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomTransforms>().Transform(scenario.Workspace.Selection.Rooms, new RectTransformation { MirrorX = true }, _ => true));
    }

    [TestMethod]
    public void DeleteRoomsUndoRestoresTheTriggerInARoomWithoutPortals()
    {
        using var scenario = new RoomStructureScenario();
        var room1 = scenario.Room1;

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<RoomDeletion>().Delete([room1]));

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.TriggerInRoom3, scenario.Room3.Sectors[3, 3].Triggers.Single());
    }

    [TestMethod]
    public void RedoKeepsTheSameRoomsPrimaryAndLightSoNeighborEditsSurviveTheNextUndo()
    {
        using var scenario = new RoomStructureScenario();
        var neighbor = scenario.Room0;

        scenario.Workspace.Get<RoomDeletion>().Delete([scenario.Room1]);
        var first = scenario.PeekUndoInstance().Snapshot;
        var primaryCount = first.PrimaryRooms.Count;
        var lightCount = first.Rooms.Count - primaryCount;

        scenario.Workspace.Undo.Undo();
        scenario.Workspace.Undo.Redo();

        for (int cycle = 0; cycle < 2; cycle++)
        {
            var snapshot = scenario.PeekUndoInstance().Snapshot;
            Assert.AreEqual(primaryCount, snapshot.PrimaryRooms.Count, $"Primary rooms after cycle {cycle + 1}");
            Assert.AreEqual(lightCount, snapshot.Rooms.Count - snapshot.PrimaryRooms.Count, $"Light rooms after cycle {cycle + 1}");

            scenario.Workspace.Undo.Undo();
            scenario.Workspace.Undo.Redo();
        }

        neighbor.Sectors[7, 7].Floor.XnZn = 512;

        scenario.Workspace.Undo.Undo();

        Assert.AreSame(scenario.Room1, scenario.Level.Rooms[1]);
        Assert.AreEqual(512, neighbor.Sectors[7, 7].Floor.XnZn);
    }

    [TestMethod]
    public void RedoOfASplitIsRefusedWhenARoomWasPastedIntoTheSlotTheUndoFreed()
    {
        using var scenario = new RoomStructureScenario();
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });

        scenario.Workspace.Get<RoomInteractiveCommands>().Split(null);
        var splitRoom = scenario.Level.Rooms[4];
        Assert.IsNotNull(splitRoom);

        scenario.Workspace.Undo.Undo();
        var pasted = scenario.AddForeignRoom(4);
        var before = scenario.Fingerprint;

        scenario.Workspace.Undo.Redo();

        Assert.AreEqual(before, scenario.Fingerprint);
        Assert.AreSame(pasted, scenario.Level.Rooms[4]);
        Assert.IsFalse(scenario.Workspace.Undo.RedoPossible);
    }

    // The rollback of an operation that fails halfway.

    [TestMethod]
    public void AnOperationThatThrowsHalfwayIsRolledBackWhenTheInstanceIsDisposed()
    {
        using var scenario = new RoomStructureScenario();

        // A free slot for the room that the operation makes before it fails.
        var before = scenario.Fingerprint;
        var slots = (Room?[])scenario.Level.Rooms.Clone();

        Assert.ThrowsException<InvalidOperationException>(() =>
        {
            using var undo = new RoomStructureUndoInstance(scenario.Workspace.Undo, [scenario.Room1]);

            // The operation changes the room, makes a room in a free slot, and then fails.
            scenario.Room1.RemoveObject(scenario.Level, scenario.Light);
            scenario.Level.AssignRoomToFree(new Room(scenario.Level, 3, 3, Vector3.Zero, "Made by the operation"));

            throw new InvalidOperationException("The operation failed.");
        });

        Assert.AreEqual(before, scenario.Fingerprint);
        scenario.AssertSlots(slots);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible, "A rolled back operation is no step of the history.");
    }

    // A refused operation.

    [TestMethod]
    public void AnOperationThatNeedsAFreeSlotIsRefusedBeforeItChangesAnything()
    {
        using var scenario = new RoomStructureScenario();

        // Fill every free slot. SplitRoom used to fail with an exception when it assigned the slot of the split room, after it changed the room, and the undo instance rolled that back;
        // the command now refuses first, with the toast of the command that adds a room, so there is nothing to roll back.
        for (int slot = 4; slot < scenario.Level.Rooms.Length; slot++)
            scenario.Level.Rooms[slot] = new Room(scenario.Level, 3, 3, Vector3.Zero, $"Filler {slot}");

        var messages = new List<string>();

        scenario.Workspace.Hear(eventObject =>
        {
            if (eventObject is NotificationPostedMessage message)
                messages.Add(message.Text);
        });
        scenario.Workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(4, 4), End = new VectorInt2(12, 12) });
        var before = scenario.Fingerprint;
        var slots = (Room?[])scenario.Level.Rooms.Clone();

        scenario.Workspace.Get<RoomInteractiveCommands>().Split(null);

        Assert.AreEqual(before, scenario.Fingerprint);
        scenario.AssertSlots(slots);
        Assert.IsFalse(scenario.Workspace.Undo.UndoPossible);
        CollectionAssert.AreEqual(new[] { "Maximum amount of rooms reached. Can't create new room." }, messages);
    }
}
