using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Lights;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests;

/// <summary>Which rooms an edit lights again: at once in the lighting mode, marked for later in every other mode, and each room once.</summary>
[TestClass]
public class LightingOfEditsTests
{
    [TestMethod]
    public void DeferredLightingUpdateInvalidatesWithoutAMessage()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        room.RebuildLighting(highQualityLighting: false);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Lighting.UpdateRoom(room);

        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void ImmediateLightingUpdateRelightsAndLeavesTheLevelSaved()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        room.InvalidateLighting();
        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        room.InvalidateLighting();
        workspace.Lighting.UpdateRoom(room);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms.Count);
        Assert.AreSame(room, relitRooms[0]);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void EnteringLightingModeRelightsOnlyPendingRooms()
    {
        using var workspace = CreateWorkspace();
        var cleanRoom = workspace.Level.Rooms[0];

        var pendingRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = pendingRoom;

        cleanRoom.RebuildLighting(highQualityLighting: false);
        pendingRoom.InvalidateLighting();

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        Assert.IsFalse(cleanRoom.PendingRelight);
        Assert.IsFalse(pendingRoom.PendingRelight);
        Assert.AreEqual(1, relitRooms.Count);
        Assert.AreSame(pendingRoom, relitRooms[0]);
    }

    [TestMethod]
    public void RelightBakesOutsideTheLightingMode_OnceARoom_WithoutUnsavedChanges()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        room.InvalidateLighting();

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Lighting.Relight([room, room]);

        Assert.AreNotEqual(EditorMode.Lighting, workspace.Modes.Mode);
        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void SameRoomLightTransformUndoRelightsOneRoom()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);

        workspace.Modes.SwitchMode(EditorMode.Lighting);
        workspace.Lighting.UpdateRoom(room);

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        var undo = new TransformObjectUndoInstance(workspace.Undo, light);

        light.Position += new Vector3(1024.0f, 0.0f, 0.0f);
        workspace.Lighting.UpdateRoom(room);
        relitRooms.Clear();

        undo.UndoAction();

        Assert.AreEqual(Vector3.Zero, light.Position);
        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms.Count);
        Assert.AreSame(room, relitRooms[0]);
    }

    [TestMethod]
    public void BulkLightingUpdateDeduplicatesRooms()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        workspace.Modes.SwitchMode(EditorMode.Lighting);
        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        room.InvalidateLighting();
        workspace.Lighting.UpdateRooms([room, room]);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);
    }

    [TestMethod]
    public void SingleLightColorChangeDefersOutsideLightingMode()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);
        room.RebuildLighting(highQualityLighting: false);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Get<ObjectColors>().Apply(light, new Vector3(1.0f, 0.5f, 0.25f));

        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);
    }

    [TestMethod]
    public void LightGroupColorChangeRelightsEachAffectedRoomOnce()
    {
        using var workspace = CreateWorkspace();
        var sourceRoom = workspace.Level.Rooms[0];

        var destinationRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = destinationRoom;

        var sourceLight = new LightInstance(LightType.Point);
        var destinationLight = new LightInstance(LightType.Point);

        sourceRoom.AddObject(workspace.Level, sourceLight);
        destinationRoom.AddObject(workspace.Level, destinationLight);

        sourceRoom.RebuildLighting(highQualityLighting: false);
        destinationRoom.RebuildLighting(highQualityLighting: false);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        var group = new ObjectGroup(sourceLight)
        {
            destinationLight
        };

        var color = new Vector3(1.0f, 0.5f, 0.25f);
        workspace.Get<ObjectColors>().Apply(group, color);

        Assert.AreEqual(color, sourceLight.Color);
        Assert.AreEqual(color, destinationLight.Color);

        Assert.AreEqual(1, relitRooms.Count(relit => relit == sourceRoom));
        Assert.AreEqual(1, relitRooms.Count(relit => relit == destinationRoom));
    }

    [TestMethod]
    public void LightGroupTransformUndoRelightsRoomOnce()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        var firstLight = new LightInstance(LightType.Point);
        var secondLight = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, firstLight);
        room.AddObject(workspace.Level, secondLight);
        room.RebuildLighting(highQualityLighting: false);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var group = new ObjectGroup(firstLight)
        {
            secondLight
        };

        workspace.Undo.PushObjectTransformed(group);
        group.Position += new Vector3(1024.0f, 0.0f, 0.0f);
        workspace.Lighting.UpdateRoom(room);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Undo.Undo();

        Assert.AreEqual(Vector3.Zero, firstLight.Position);
        Assert.AreEqual(Vector3.Zero, secondLight.Position);
        Assert.AreEqual(1, relitRooms);

        relitRooms = 0;
        workspace.Undo.Redo();

        Assert.AreEqual(new Vector3(1024.0f, 0.0f, 0.0f), firstLight.Position);
        Assert.AreEqual(new Vector3(1024.0f, 0.0f, 0.0f), secondLight.Position);
        Assert.AreEqual(1, relitRooms);
    }

    [TestMethod]
    public void LightGroupPropertyUndoRelightsRoomOnce()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        var firstLight = new LightInstance(LightType.Point)
        {
            Color = new Vector3(0.25f, 0.5f, 0.75f)
        };

        var secondLight = new LightInstance(LightType.Point)
        {
            Color = new Vector3(0.75f, 0.5f, 0.25f)
        };

        room.AddObject(workspace.Level, firstLight);
        room.AddObject(workspace.Level, secondLight);
        room.RebuildLighting(highQualityLighting: false);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var group = new ObjectGroup(firstLight)
        {
            secondLight
        };

        workspace.Undo.PushObjectPropertyChanged(group);
        group.Color = new Vector3(1.0f, 1.0f, 1.0f);
        workspace.Lighting.UpdateRoom(room);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Undo.Undo();

        Assert.AreEqual(new Vector3(0.25f, 0.5f, 0.75f), firstLight.Color);
        Assert.AreEqual(new Vector3(0.75f, 0.5f, 0.25f), secondLight.Color);
        Assert.AreEqual(1, relitRooms);

        relitRooms = 0;
        workspace.Undo.Redo();

        Assert.AreEqual(Vector3.One, firstLight.Color);
        Assert.AreEqual(Vector3.One, secondLight.Color);
        Assert.AreEqual(1, relitRooms);
    }

    [TestMethod]
    public void CrossRoomLightTransformUndoRelightsBothRooms()
    {
        using var workspace = CreateWorkspace();
        var sourceRoom = workspace.Level.Rooms[0];

        var destinationRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = destinationRoom;

        var light = new LightInstance(LightType.Point);
        workspace.Modes.SwitchMode(EditorMode.Lighting);

        sourceRoom.AddObject(workspace.Level, light);
        workspace.Lighting.UpdateRoom(sourceRoom);

        var undo = new TransformObjectUndoInstance(workspace.Undo, light);

        destinationRoom.MoveObjectFrom(workspace.Level, sourceRoom, light);
        workspace.Lighting.UpdateRooms([sourceRoom, destinationRoom]);

        undo.UndoAction();

        Assert.AreSame(sourceRoom, light.Room);
        Assert.IsFalse(sourceRoom.PendingRelight);
        Assert.IsFalse(destinationRoom.PendingRelight);
    }

    [TestMethod]
    public void NormalLightMovesRelightBothRoomsAndMixedRoomGroupsOnce()
    {
        using var workspace = CreateWorkspace();
        var sourceRoom = workspace.Level.Rooms[0];

        var destinationRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = destinationRoom;

        var firstLight = new LightInstance(LightType.Point);
        var secondLight = new LightInstance(LightType.Point);

        sourceRoom.AddObject(workspace.Level, firstLight);
        destinationRoom.AddObject(workspace.Level, secondLight);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        workspace.Get<ObjectTransforms>().MoveToSector(firstLight, destinationRoom, new VectorInt2(1, 1));

        Assert.AreSame(destinationRoom, firstLight.Room);
        Assert.IsFalse(sourceRoom.PendingRelight);
        Assert.IsFalse(destinationRoom.PendingRelight);

        Assert.AreEqual(1, relitRooms.Count(relit => relit == sourceRoom));
        Assert.AreEqual(1, relitRooms.Count(relit => relit == destinationRoom));

        relitRooms.Clear();
        workspace.Lighting.UpdateRoom(destinationRoom);
        relitRooms.Clear();

        workspace.Get<ObjectInteractiveCommands>().MoveToRoom(secondLight, sourceRoom);

        Assert.AreSame(sourceRoom, secondLight.Room);
        Assert.IsFalse(sourceRoom.PendingRelight);
        Assert.IsFalse(destinationRoom.PendingRelight);

        Assert.AreEqual(1, relitRooms.Count(relit => relit == sourceRoom));
        Assert.AreEqual(1, relitRooms.Count(relit => relit == destinationRoom));

        relitRooms.Clear();

        var mixedRoomGroup = new ObjectGroup(firstLight)
        {
            secondLight
        };

        workspace.Lighting.UpdateRooms(LitRooms.Of(mixedRoomGroup));

        Assert.AreEqual(1, relitRooms.Count(relit => relit == sourceRoom));
        Assert.AreEqual(1, relitRooms.Count(relit => relit == destinationRoom));
    }

    [TestMethod]
    public void NormalNonLightMoveDoesNotRelightRooms()
    {
        using var workspace = CreateWorkspace();
        var sourceRoom = workspace.Level.Rooms[0];

        var destinationRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = destinationRoom;

        var camera = new CameraInstance();
        sourceRoom.AddObject(workspace.Level, camera);
        sourceRoom.RebuildLighting(highQualityLighting: false);
        destinationRoom.RebuildLighting(highQualityLighting: false);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Get<ObjectTransforms>().MoveToSector(camera, destinationRoom, new VectorInt2(1, 1));

        Assert.AreSame(destinationRoom, camera.Room);
        Assert.IsFalse(sourceRoom.PendingRelight);
        Assert.IsFalse(destinationRoom.PendingRelight);
        Assert.AreEqual(0, relitRooms);
    }

    [TestMethod]
    public void PreviewQualityChangeDefersOutsideLightingAndRelightsInLightingMode()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        room.RebuildLighting(highQualityLighting: false);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        _ = workspace.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, true).Result;
        workspace.Get<ISettingsAnnouncer>().AnnounceApplied();

        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);

        _ = workspace.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, false).Result;
        workspace.Get<ISettingsAnnouncer>().AnnounceApplied();

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(2, relitRooms);
    }

    [TestMethod]
    public void LevelLightQualityChangeWaitsForHighQualityPreviewAndRelightsWhenActive()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        room.RebuildLighting(highQualityLighting: false);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        var settings = workspace.Level.Settings.Clone();
        settings.DefaultLightQuality = LightQuality.High;
        workspace.Document.UpdateLevelSettings(settings);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);

        _ = workspace.Settings.SetAsync(ViewportSettings.HighQualityLightPreview, true).Result;
        workspace.Get<ISettingsAnnouncer>().AnnounceApplied();

        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);

        settings = workspace.Level.Settings.Clone();
        settings.OverrideIndividualLightQualitySettings = true;
        workspace.Document.UpdateLevelSettings(settings);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(2, relitRooms);
    }

    [TestMethod]
    public void DeletingLightRelightsWithoutAGeometryMessage()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);
        workspace.Modes.SwitchMode(EditorMode.Lighting);

        int relitRooms = 0;
        var geometryEventCount = 0;

        workspace.Hear(message =>
        {
            if (message is RoomsRelitMessage relit)
                relitRooms += relit.Rooms.Count;
            else if (message is RoomGeometryChangedMessage)
                geometryEventCount++;
        });

        workspace.Get<ObjectRemoval>().Remove(light);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);
        Assert.AreEqual(0, geometryEventCount);
    }

    [TestMethod]
    public void UndoDeletedLightRelightsRoomOnce()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);
        workspace.Modes.SwitchMode(EditorMode.Lighting);

        var undo = new AddRemoveObjectUndoInstance(workspace.Undo, light, created: false);
        workspace.Get<ObjectRemoval>().Remove(light);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        undo.UndoAction();

        Assert.AreSame(room, light.Room);
        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);
    }

    [TestMethod]
    public void DynamicOnlyLightChangeAnnouncesTheObjectWithoutRelighting()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);
        room.RebuildLighting(highQualityLighting: false);

        workspace.Selection.SelectObject(light);
        workspace.Document.MarkSaved();

        var objectChangeCount = 0;

        workspace.Hear(message =>
        {
            if (message is ObjectChangedMessage)
                objectChangeCount++;
        });

        workspace.Get<LightEdits>().Set(light, false, static (currentLight, value) => currentLight.IsDynamicallyUsed == value,
            static (currentLight, value) => currentLight.IsDynamicallyUsed = value, recordUndo: false, relight: false);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, objectChangeCount);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void StaticLightChangeStillRelights()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];
        var light = new LightInstance(LightType.Point);

        room.AddObject(workspace.Level, light);
        room.RebuildLighting(highQualityLighting: false);

        workspace.Selection.SelectObject(light);

        workspace.Get<LightEdits>().Set(light, false, static (currentLight, value) => currentLight.IsStaticallyUsed == value,
            static (currentLight, value) => currentLight.IsStaticallyUsed = value, recordUndo: false);

        Assert.IsTrue(room.PendingRelight);
    }

    [TestMethod]
    public void ResetLightRotationRelightsAffectedRoom()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        var light = new LightInstance(LightType.Point)
        {
            RotationX = 30.0f,
            RotationY = 45.0f
        };

        room.AddObject(workspace.Level, light);

        workspace.Modes.SwitchMode(EditorMode.Lighting);
        workspace.Lighting.UpdateRoom(room);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Get<ObjectTransforms>().ResetRotation(light);

        Assert.AreEqual(0.0f, light.RotationX);
        Assert.AreEqual(0.0f, light.RotationY);

        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(1, relitRooms);
    }

    [TestMethod]
    public void ResetLightRotationDefersOutsideLightingMode()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        var light = new LightInstance(LightType.Point)
        {
            RotationY = 45.0f
        };

        room.AddObject(workspace.Level, light);
        room.RebuildLighting(highQualityLighting: false);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Get<ObjectTransforms>().ResetRotation(light);

        Assert.AreEqual(0.0f, light.RotationY);
        Assert.IsTrue(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);
    }

    [TestMethod]
    public void ResetNonLightRotationDoesNotRelightRoom()
    {
        using var workspace = CreateWorkspace();
        var room = workspace.Level.Rooms[0];

        var staticInstance = new StaticInstance
        {
            RotationY = 45.0f
        };

        room.AddObject(workspace.Level, staticInstance);
        room.RebuildLighting(highQualityLighting: false);

        workspace.Modes.SwitchMode(EditorMode.Lighting);

        int relitRooms = 0;

        workspace.Hear(message => relitRooms += message is RoomsRelitMessage relit ? relit.Rooms.Count : 0);

        workspace.Get<ObjectTransforms>().ResetRotation(staticInstance);

        Assert.AreEqual(0.0f, staticInstance.RotationY);
        Assert.IsFalse(room.PendingRelight);
        Assert.AreEqual(0, relitRooms);
    }

    [TestMethod]
    public void ResetLightGroupRotationRelightsEachAffectedRoomOnce()
    {
        using var workspace = CreateWorkspace();
        var sourceRoom = workspace.Level.Rooms[0];

        var destinationRoom = new Room(workspace.Level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1");
        workspace.Level.Rooms[1] = destinationRoom;

        var sourceLight = new LightInstance(LightType.Point)
        {
            RotationY = 30.0f
        };

        var destinationLight = new LightInstance(LightType.Point)
        {
            RotationY = 60.0f
        };

        sourceRoom.AddObject(workspace.Level, sourceLight);
        destinationRoom.AddObject(workspace.Level, destinationLight);

        workspace.Modes.SwitchMode(EditorMode.Lighting);
        workspace.Lighting.UpdateRooms([sourceRoom, destinationRoom]);

        var relitRooms = new List<Room>();

        workspace.Hear(message => relitRooms.AddRange(message is RoomsRelitMessage relit ? relit.Rooms : []));

        var group = new ObjectGroup(sourceLight)
        {
            destinationLight
        };

        group.RotationY = 45.0f;

        workspace.Get<ObjectTransforms>().ResetRotation(group);

        Assert.AreEqual(0.0f, group.RotationY);
        Assert.AreEqual(30.0f, sourceLight.RotationY);
        Assert.AreEqual(60.0f, destinationLight.RotationY);

        Assert.IsFalse(sourceRoom.PendingRelight);
        Assert.IsFalse(destinationRoom.PendingRelight);

        Assert.AreEqual(1, relitRooms.Count(relit => relit == sourceRoom));
        Assert.AreEqual(1, relitRooms.Count(relit => relit == destinationRoom));
    }

    [TestMethod]
    public void EditsOfALargeRoomLightOnlyWhatTheyReach()
    {
        using var workspace = CreateWorkspace();
        var room = new Room(workspace.Level, 48, 48, new Vector3(0.5f), "Large");
        workspace.Level.Rooms[1] = room;

        for (int x = 3; x < 48; x += 5)
        {
            for (int z = 3; z < 48; z += 5)
                room.AddObject(workspace.Level, new LightInstance(LightType.Point) { Position = new Vector3(x, 2.0f, z) * Level.SectorSizeUnit });
        }

        var light = room.Objects.OfType<LightInstance>().ElementAt(44);
        var added = new LightInstance(LightType.Spot) { RotationX = -70.0f };
        var area = new RectangleInt2(24, 24, 24, 24);

        workspace.Selection.SelectRooms([room]);
        workspace.Selection.SelectObject(light);
        workspace.Modes.SwitchMode(EditorMode.Lighting);

        Assert.AreEqual(room.RoomGeometry.VertexPositions.Count, room.RoomGeometry.RelitVertexCount, "Entering the lighting mode lights the whole room.");

        AssertPartial("moving a light", () => workspace.Get<ObjectTransforms>().MoveBy(light, new Vector3(1024.0f, 0.0f, 0.0f)));
        AssertPartial("undoing the move", workspace.Undo.Undo);
        AssertPartial("redoing the move", workspace.Undo.Redo);
        AssertPartial("changing a value", () => workspace.Get<LightEdits>().Set(light, 0.8f, static (l, value) => l.Intensity == value, static (l, value) => l.Intensity = value));
        AssertPartial("undoing the value", workspace.Undo.Undo);
        AssertPartial("placing a light", () => workspace.Get<ObjectPlacing>().Place(room, new VectorInt2(20, 20), added));
        AssertPartial("deleting a light", () => workspace.Get<ObjectRemoval>().Remove(added));

        AssertPartial("raising a sector", () =>
        {
            workspace.Undo.PushGeometryChanged(room);
            room.Sectors[24, 24].Floor.SetHeight(1024);
            workspace.Get<RoomRebuild>().RebuildArea(room, area);
        });

        AssertPartial("undoing the sector", workspace.Undo.Undo);
        AssertPartial("redoing the sector", workspace.Undo.Redo);

        void AssertPartial(string edit, Action change)
        {
            change();

            var geometry = room.RoomGeometry;
            var full = new Vector3[geometry.VertexPositions.Count];

            geometry.CalculateVertexColors(room, highQuality: false, full);

            Assert.IsFalse(room.PendingRelight, $"The room is lit after {edit}.");
            CollectionAssert.AreEqual(full, geometry.VertexColors, $"The colors after {edit} are those of a full calculation.");
            Assert.IsTrue(geometry.RelitVertexCount > 0 && geometry.RelitVertexCount < full.Length / 4, $"After {edit}, {geometry.RelitVertexCount} of {full.Length} vertices were calculated.");
        }
    }

    private static Workspace CreateWorkspace()
        => new(TestSettings.Create(), Level.CreateSimpleLevel());
}
