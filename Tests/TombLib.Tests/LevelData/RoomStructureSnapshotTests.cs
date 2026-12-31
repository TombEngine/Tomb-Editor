using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests;

[TestClass]
public class RoomStructureSnapshotTests
{
    // A new field in one of these types must be a deliberate decision: is it a value, a reference to another object
    // or a collection, and does the snapshot copy it correctly? Update the expected lists together with the snapshot.
    [TestMethod]
    public void RoomFieldsAreAllAccountedFor()
    {
        AssertFields(typeof(Room),
        [
            "Room.Added: Skipped",
            "Room.AlternateBaseRoom: Reference",
            "Room.AlternateGroup: Value",
            "Room.AlternateRoom: Reference",
            "Room.DeletedEvent: Delegate",
            "Room.IgnoredFindings: Reference",
            "Room.Level: Reference",
            "Room.Name: Value",
            "Room.PendingRelight: Skipped",
            "Room.Plain: Skipped",
            "Room.Position: Value",
            "Room.Properties: Reference",
            "Room.RoomLight: Skipped",
            "Room.RoomPicker: Skipped",
            "Room.Sectors: Array",
            "Room._objects: List",
            "Room._portalsCache: Skipped"
        ]);
    }

    [TestMethod]
    public void RoomPropertiesFieldsAreAllAccountedFor()
    {
        AssertFields(typeof(RoomProperties),
        [
            "RoomProperties.AmbientLight: Value",
            "RoomProperties.FlagCold: Value",
            "RoomProperties.FlagDamage: Value",
            "RoomProperties.FlagExcludeFromPathFinding: Value",
            "RoomProperties.FlagHorizon: Value",
            "RoomProperties.FlagNoCaustics: Value",
            "RoomProperties.FlagNoLensflare: Value",
            "RoomProperties.FlagOutside: Value",
            "RoomProperties.Hidden: Value",
            "RoomProperties.LightEffect: Value",
            "RoomProperties.LightEffectStrength: Value",
            "RoomProperties.LightInterpolationMode: Value",
            "RoomProperties.Locked: Value",
            "RoomProperties.Reverberation: Value",
            "RoomProperties.Tags: List",
            "RoomProperties.Type: Value",
            "RoomProperties.TypeStrength: Value"
        ]);
    }

    [TestMethod]
    public void SectorFieldsAreAllAccountedFor()
    {
        AssertFields(typeof(Sector),
        [
            "Sector.Ceiling: Value",
            "Sector.CeilingPortal: Reference",
            "Sector.ExtraCeilingSplits: List",
            "Sector.ExtraFloorSplits: List",
            "Sector.Flags: Value",
            "Sector.Floor: Value",
            "Sector.FloorPortal: Reference",
            "Sector.ForceFloorSolid: Value",
            "Sector.GhostBlock: Reference",
            "Sector.Looks: Reference",
            "Sector.Triggers: List",
            "Sector.Type: Value",
            "Sector.WallPortal: Reference"
        ]);

        AssertFields(typeof(SectorLooks),
        [
            "SectorLooks._addedFaces: Value",
            "SectorLooks._faceTextures: Dictionary"
        ]);

        AssertFields(typeof(SectorSplit),
        [
            "SectorSplit.XnZn: Value",
            "SectorSplit.XnZp: Value",
            "SectorSplit.XpZn: Value",
            "SectorSplit.XpZp: Value"
        ]);
    }

    // Reference and collection fields of the object types are the ones that can hide a mutable object the snapshot
    // does not copy. The values (positions, rotations, ids, strings) are copied by value and need no review.
    [TestMethod]
    public void ObjectReferenceFieldsAreAllAccountedFor()
    {
        var actual = typeof(ObjectInstance).Assembly.GetTypes()
            .Where(type => typeof(ObjectInstance).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(RoomStructureSnapshot.DescribeFields)
            .Where(line => !line.EndsWith(": Value", StringComparison.Ordinal) && !line.EndsWith(": Delegate", StringComparison.Ordinal))
            .Distinct()
            .OrderBy(line => line, StringComparer.Ordinal)
            .ToList();

        // The portal properties and the Lua property containers are only replaced, never changed in place, by the room structure operations.
        string[] expected =
        [
            "ImportedGeometryInstance.Model: Reference",
            "MoveableInstance.LuaProperties: Reference",
            "ObjectGroup._objects: Set",
            "ObjectGroup._rootObject: Reference",
            "ObjectInstance.Room: Reference",
            "PortalInstance._adjoiningRoom: Reference",
            "PortalInstance.Properties: Reference",
            "PositionAndScriptBasedObjectInstance._scriptTable: Reference",
            "StaticInstance.LuaProperties: Reference",
            "TriggerInstance._extra: Reference",
            "TriggerInstance._plugin: Reference",
            "TriggerInstance._target: Reference",
            "TriggerInstance._timer: Reference",
            "VolumeInstance.EventSet: Reference"
        ];

        CollectionAssert.AreEqual(expected.OrderBy(line => line, StringComparer.Ordinal).ToList(), actual);
    }

    [TestMethod]
    public void RestoreBringsBackADeletedRoomWithTheSameObjectsAndIds()
    {
        var level = Level.CreateSimpleLevel();
        var (room0, room1, camera, trigger) = BuildTwoRoomLevel(level);

        var portal0 = room0.Portals.Single();
        var portal1 = room1.Portals.Single();
        var triggerSector = room0.Sectors[5, 5];

        var snapshot = RoomStructureSnapshot.Capture(level, [room1]);

        level.DeleteRoom(room1);

        Assert.IsNull(level.Rooms[1]);
        Assert.IsFalse(room0.Portals.Any());
        Assert.IsFalse(triggerSector.Triggers.Contains(trigger));
        Assert.IsNull(level.GlobalScriptingIdsTable[7]);

        var restored = snapshot.Restore();

        CollectionAssert.AreEquivalent(new[] { room0, room1 }, restored.ToList());
        Assert.AreSame(room0, level.Rooms[0]);
        Assert.AreSame(room1, level.Rooms[1]);
        Assert.AreSame(portal0, room0.Portals.Single());
        Assert.AreSame(portal1, room1.Portals.Single());
        Assert.AreSame(room1, portal0.AdjoiningRoom);
        Assert.AreSame(camera, room1.Objects.Single());
        Assert.AreSame(room1, camera.Room);
        Assert.AreEqual(7u, camera.ScriptId);
        Assert.AreSame(camera, level.GlobalScriptingIdsTable[7]);
        Assert.AreEqual(1, triggerSector.Triggers.Count);
        Assert.AreSame(trigger, triggerSector.Triggers[0]);
        Assert.AreSame(room0, trigger.Room);
        Assert.AreSame(camera, trigger.Target);
    }

    [TestMethod]
    public void RestoreKeepsTheOrderOfTriggersOnASector()
    {
        var level = Level.CreateSimpleLevel();
        var (room0, room1, camera, trigger) = BuildTwoRoomLevel(level);

        var second = new TriggerInstance(new RectangleInt2(5, 5, 5, 5)) { TargetType = TriggerTargetType.FinishLevel };
        room0.AddObject(level, second);
        var sector = room0.Sectors[5, 5];

        CollectionAssert.AreEqual(new[] { trigger, second }, sector.Triggers);

        var snapshot = RoomStructureSnapshot.Capture(level, [room1]);
        level.DeleteRoom(room1);

        CollectionAssert.AreEqual(new[] { second }, sector.Triggers);

        snapshot.Restore();

        CollectionAssert.AreEqual(new[] { trigger, second }, sector.Triggers);
    }

    [TestMethod]
    public void RestoreUndoesAFlipRoomPairChange()
    {
        var level = Level.CreateSimpleLevel();
        var (room0, room1, _, _) = BuildTwoRoomLevel(level);

        var flip = RoomCopy.Create(room1, level, instance => instance.CopyToAlternateRooms);
        var snapshot = RoomStructureSnapshot.Capture(level, [room1]);

        level.AssignRoomToFree(flip);
        room1.AlternateGroup = 3;
        room1.AlternateRoom = flip;
        flip.AlternateGroup = 3;
        flip.AlternateBaseRoom = room1;

        snapshot.Commit();
        CollectionAssert.AreEqual(new[] { flip }, snapshot.CreatedRooms.ToArray());

        snapshot.Restore();

        Assert.IsNull(room1.AlternateRoom);
        Assert.AreEqual(-1, room1.AlternateGroup);
        Assert.IsFalse(level.Rooms.Contains(flip));
        Assert.AreSame(room0, level.Rooms[0]);
    }

    [TestMethod]
    public void RestoreCopiesCollectionsIntoTheSameInstances()
    {
        var level = Level.CreateSimpleLevel();
        var room = level.Rooms[0];
        var sector = room.Sectors[4, 4];
        sector.ExtraFloorSplits.Add(new SectorSplit { XnZn = 256 });
        room.Properties.Tags.Add("alpha");

        var floorSplits = sector.ExtraFloorSplits;
        var tags = room.Properties.Tags;
        var snapshot = RoomStructureSnapshot.Capture(level, [room]);

        sector.ExtraFloorSplits[0].XnZn = 512;
        sector.ExtraFloorSplits.Add(new SectorSplit());
        tags.Clear();
        tags.Add("beta");
        sector.Type = SectorType.Wall;

        snapshot.Restore();

        Assert.AreSame(floorSplits, sector.ExtraFloorSplits);
        Assert.AreEqual(1, floorSplits.Count);
        Assert.AreEqual(256, floorSplits[0].XnZn);
        Assert.AreSame(tags, room.Properties.Tags);
        CollectionAssert.AreEqual(new[] { "alpha" }, tags);
        Assert.AreEqual(SectorType.Floor, sector.Type);
    }

    [TestMethod]
    public void RestoreLeavesScriptIdsOfUnrelatedObjectsAlone()
    {
        var level = Level.CreateSimpleLevel();
        var (room0, room1, _, _) = BuildTwoRoomLevel(level);

        // The portal pairs room0 with room1, so room0 is part of the snapshot. A third room is not.
        var room2 = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 2") { Position = new VectorInt3(0, 0, 40) };
        level.Rooms[2] = room2;
        var other = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f) };
        room2.AddObject(level, other);

        var snapshot = RoomStructureSnapshot.Capture(level, [room1]);

        // An edit that no undo entry covers: the snapshot must not take the ID away again.
        other.ScriptId = 20;

        level.DeleteRoom(room1);
        snapshot.Restore();

        Assert.AreSame(other, level.GlobalScriptingIdsTable[20]);
        Assert.AreSame(room0, level.Rooms[0]);
    }

    // Room 0 and room 1 share a wall portal. Room 1 holds a camera with script ID 7, room 0 a trigger that points to it.
    private static (Room Room0, Room Room1, CameraInstance Camera, TriggerInstance Trigger) BuildTwoRoomLevel(Level level)
    {
        var room0 = level.Rooms[0];
        var room1 = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1")
        {
            Position = new VectorInt3(Room.DefaultRoomDimensions - 2, 0, 0)
        };
        level.Rooms[1] = room1;

        room0.AddObject(level, new PortalInstance(new RectangleInt2(Room.DefaultRoomDimensions - 1, 1, Room.DefaultRoomDimensions - 1, 18), PortalDirection.WallPositiveX, room1));

        var camera = new CameraInstance { Position = new Vector3(3072.0f, 0.0f, 3072.0f) };
        room1.AddObject(level, camera);
        camera.ScriptId = 7;

        var trigger = new TriggerInstance(new RectangleInt2(5, 5, 5, 5)) { TargetType = TriggerTargetType.Camera, Target = camera };
        room0.AddObject(level, trigger);

        return (room0, room1, camera, trigger);
    }

    private static void AssertFields(Type type, string[] expected)
        => CollectionAssert.AreEqual(expected, RoomStructureSnapshot.DescribeFields(type).ToList());
}
