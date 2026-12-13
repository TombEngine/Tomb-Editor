using System.Numerics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests;

/// <summary>
/// A trigger can point at an object or a room through its target, its timer or its extra parameter (a flip effect that works on one static
/// mesh or one room keeps that object in the timer). Deleting the object or the room removes every such trigger, whichever parameter holds
/// the reference, so that no trigger is left that points at something that is no longer part of the level.
/// </summary>
[TestClass]
public class TriggerReferenceDeletionTests
{
    // The flip effects whose timer is a static mesh ("Shatter static") and a room ("Stop all rotations of moveables in room").
    private const ushort StaticTimerEffect = 160;
    private const ushort RoomTimerEffect = 176;

    [TestMethod]
    public void DeletingAnObjectRemovesTheTriggerThatTargetsIt()
    {
        var (level, room) = CreateLevel();
        var camera = AddCamera(level, room, 1);
        var trigger = AddTrigger(level, room, new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Camera, Target = camera });

        room.RemoveObject(level, camera);

        CollectionAssert.AreEqual(new[] { room }, level.DeleteTriggersForObject(camera));
        Assert.IsNull(trigger.Room);
        Assert.AreEqual(0, room.Sectors[1, 1].Triggers.Count);
    }

    [TestMethod]
    public void DeletingAnObjectRemovesTheTriggerWhoseTimerIsThatObject()
    {
        var (level, room) = CreateLevel();
        var mesh = AddStatic(level, room, 1);
        var trigger = AddTrigger(level, room, CreateStaticTimerTrigger(mesh, new RectangleInt2(1, 1, 1, 1)));

        room.RemoveObject(level, mesh);

        CollectionAssert.AreEqual(new[] { room }, level.DeleteTriggersForObject(mesh));
        Assert.IsNull(trigger.Room);
        Assert.AreEqual(0, room.Sectors[1, 1].Triggers.Count);
        Assert.AreSame(mesh, trigger.Timer, "The trigger keeps its parameters, so that an undo can put it back as it was.");
    }

    [TestMethod]
    public void DeletingAnObjectRemovesTheTriggerWhoseExtraIsThatObject()
    {
        var (level, room) = CreateLevel();
        var camera = AddCamera(level, room, 1);
        var trigger = AddTrigger(level, room, new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = new TriggerParameterUshort(3),
            Timer = new TriggerParameterUshort(1),
            Extra = camera
        });

        room.RemoveObject(level, camera);

        CollectionAssert.AreEqual(new[] { room }, level.DeleteTriggersForObject(camera));
        Assert.IsNull(trigger.Room);
        Assert.AreSame(camera, trigger.Extra);
    }

    [TestMethod]
    public void DeletingAnObjectFindsTheTriggersInEveryRoomAndReportsOnlyTheRoomsThatLostOne()
    {
        var (level, room) = CreateLevel();
        var other = AddRoom(level, "Other");
        var untouched = AddRoom(level, "Untouched");
        var mesh = AddStatic(level, room, 1);
        var otherMesh = AddStatic(level, room, 2);
        var inSameRoom = AddTrigger(level, room, CreateStaticTimerTrigger(mesh, new RectangleInt2(3, 3, 3, 3)));
        var inOtherRoom = AddTrigger(level, other, CreateStaticTimerTrigger(mesh, new RectangleInt2(2, 2, 2, 2)));
        var forOtherMesh = AddTrigger(level, untouched, CreateStaticTimerTrigger(otherMesh, new RectangleInt2(2, 2, 2, 2)));

        room.RemoveObject(level, mesh);

        var affected = level.DeleteTriggersForObject(mesh);

        CollectionAssert.AreEquivalent(new[] { room, other }, affected);
        Assert.IsNull(inSameRoom.Room);
        Assert.IsNull(inOtherRoom.Room);
        Assert.AreSame(untouched, forOtherMesh.Room, "A trigger of another object stays.");
    }

    [TestMethod]
    public void DeletingAGroupRemovesTheTriggersOfEveryMember()
    {
        var (level, room) = CreateLevel();
        var first = AddStatic(level, room, 1);
        var second = AddStatic(level, room, 2);
        var firstTrigger = AddTrigger(level, room, CreateStaticTimerTrigger(first, new RectangleInt2(3, 3, 3, 3)));
        var secondTrigger = AddTrigger(level, room, CreateStaticTimerTrigger(second, new RectangleInt2(4, 4, 4, 4)));

        room.RemoveObject(level, first);
        room.RemoveObject(level, second);

        CollectionAssert.AreEqual(new[] { room }, level.DeleteTriggersForObject(new ObjectGroup([first, second])));
        Assert.IsNull(firstTrigger.Room);
        Assert.IsNull(secondTrigger.Room);
    }

    [TestMethod]
    public void DeletingAnObjectThatNoTriggerPointsAtChangesNothing()
    {
        var (level, room) = CreateLevel();
        var mesh = AddStatic(level, room, 1);
        var otherMesh = AddStatic(level, room, 2);
        var trigger = AddTrigger(level, room, CreateStaticTimerTrigger(otherMesh, new RectangleInt2(3, 3, 3, 3)));

        room.RemoveObject(level, mesh);

        Assert.AreEqual(0, level.DeleteTriggersForObject(mesh).Count);
        Assert.AreSame(room, trigger.Room);
    }

    [TestMethod]
    public void DeletingARoomRemovesTheTriggersOfOtherRoomsThatPointAtIt()
    {
        var (level, room) = CreateLevel();
        var doomed = AddRoom(level, "Doomed");
        var untouched = AddRoom(level, "Untouched");
        var byTimer = AddTrigger(level, room, CreateRoomTimerTrigger(doomed, new RectangleInt2(1, 1, 1, 1)));
        var byTarget = AddTrigger(level, room, new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.FlipMap, Target = doomed });
        var byExtra = AddTrigger(level, untouched, new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.ActionNg, Timer = new TriggerParameterUshort(1), Extra = doomed });
        var other = AddTrigger(level, untouched, CreateRoomTimerTrigger(room, new RectangleInt2(2, 2, 2, 2)));

        var affected = level.DeleteRoom(doomed);

        CollectionAssert.AreEquivalent(new[] { room, untouched }, affected);
        Assert.IsNull(byTimer.Room);
        Assert.IsNull(byTarget.Room);
        Assert.IsNull(byExtra.Room);
        Assert.AreSame(untouched, other.Room, "A trigger of another room stays.");
        Assert.AreSame(doomed, byTimer.Timer, "The trigger keeps its parameters, so that an undo can put it back as it was.");
    }

    [TestMethod]
    public void DeletingARoomReportsOnlyTheRoomsThatLostATrigger()
    {
        var (level, room) = CreateLevel();
        var doomed = AddRoom(level, "Doomed");
        var untouched = AddRoom(level, "Untouched");

        AddTrigger(level, room, CreateRoomTimerTrigger(doomed, new RectangleInt2(1, 1, 1, 1)));
        AddTrigger(level, untouched, CreateRoomTimerTrigger(room, new RectangleInt2(1, 1, 1, 1)));

        CollectionAssert.AreEqual(new[] { room }, level.DeleteRoom(doomed));
    }

    // A level that is saved after such a delete must not carry a reference that points at some other object: the writer numbers a parameter that is
    // not part of the level 0, like the first object of the level (and the first room), so the trigger would come back pointing at that.
    [TestMethod]
    public void ASavedLevelHasNoTriggerThatPointsAtADeletedObject()
    {
        var (level, room) = CreateLevel();
        var mesh = AddStatic(level, room, 1);

        AddTrigger(level, room, CreateStaticTimerTrigger(mesh, new RectangleInt2(3, 3, 3, 3)));

        room.RemoveObject(level, mesh);
        level.DeleteTriggersForObject(mesh);

        var loaded = SaveAndLoad(level);
        var survivors = loaded.Rooms[0].Triggers.ToList();

        Assert.AreEqual(0, survivors.Count, "The saved level holds a trigger whose timer points at " + survivors.FirstOrDefault()?.Timer?.GetType().Name + ".");
    }

    [TestMethod]
    public void ASavedLevelHasNoTriggerThatPointsAtADeletedRoom()
    {
        var (level, room) = CreateLevel();
        var doomed = AddRoom(level, "Doomed");

        AddTrigger(level, room, CreateRoomTimerTrigger(doomed, new RectangleInt2(1, 1, 1, 1)));
        level.DeleteRoom(doomed);

        var loaded = SaveAndLoad(level);

        var survivors = loaded.Rooms[0].Triggers.ToList();

        Assert.AreEqual(0, survivors.Count, "The saved level holds a trigger whose timer points at " + survivors.FirstOrDefault()?.Timer + ".");
    }

    // The floor data of a flat sector with a flip effect trigger whose timer is a deleted room or a deleted static mesh: the compiler looks the room up in its room table
    // and throws for a room that is not part of the level, and it writes the script ID that the static mesh had, which a new static mesh can take over.
    [TestMethod]
    public void TheFloorDataOfALevelHasNoTriggerThatPointsAtADeletedRoom()
    {
        var (level, room) = CreateLevel();
        var doomed = AddRoom(level, "Doomed");

        AddTrigger(level, room, CreateRoomTimerTrigger(doomed, new RectangleInt2(1, 1, 1, 1)));
        level.DeleteRoom(doomed);

        Assert.AreEqual(0, BuildFloorData(level, room, new VectorInt2(1, 1)).Count);
    }

    [TestMethod]
    public void TheFloorDataOfALevelHasNoTriggerThatPointsAtADeletedStatic()
    {
        var (level, room) = CreateLevel();
        var mesh = AddStatic(level, room, 1);

        mesh.AllocateNewScriptId();
        AddTrigger(level, room, CreateStaticTimerTrigger(mesh, new RectangleInt2(1, 1, 1, 1)));

        room.RemoveObject(level, mesh);
        level.DeleteTriggersForObject(mesh);

        // A new static mesh takes the script ID that the deleted one gave up.
        var successor = AddStatic(level, room, 2);

        successor.AllocateNewScriptId();

        Assert.AreEqual(0, BuildFloorData(level, room, new VectorInt2(1, 1)).Count);
    }

    [TestMethod]
    public void TheFloorDataOfATriggerWithALiveStaticIsBuilt()
    {
        var (level, room) = CreateLevel();
        var mesh = AddStatic(level, room, 1);

        mesh.AllocateNewScriptId();
        AddTrigger(level, room, CreateStaticTimerTrigger(mesh, new RectangleInt2(1, 1, 1, 1)));

        // The setup word, then the action: the flip effect number and the timer, which holds the script ID of the static mesh.
        Assert.IsTrue(BuildFloorData(level, room, new VectorInt2(1, 1)).Count > 0, "The trigger of a static mesh that is part of the level is not compiled.");
    }

    private static (Level Level, Room Room) CreateLevel()
    {
        NgCatalogLoader.EnsureLoaded();

        var level = Level.CreateSimpleLevel(TRVersion.Game.TRNG);

        return (level, level.Rooms[0]);
    }

    private static Room AddRoom(Level level, string name)
    {
        var room = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, name);

        level.AssignRoomToFree(room);
        return room;
    }

    private static CameraInstance AddCamera(Level level, Room room, int sector)
    {
        var camera = new CameraInstance { Position = new Vector3(sector * 1024.0f + 512.0f, 0.0f, 512.0f) };

        room.AddObject(level, camera);
        return camera;
    }

    private static StaticInstance AddStatic(Level level, Room room, int sector)
    {
        var mesh = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(sector * 1024.0f + 512.0f, 0.0f, 1536.0f) };

        room.AddObject(level, mesh);
        return mesh;
    }

    private static TriggerInstance AddTrigger(Level level, Room room, TriggerInstance trigger)
    {
        room.AddObject(level, trigger);
        return trigger;
    }

    private static TriggerInstance CreateStaticTimerTrigger(StaticInstance mesh, RectangleInt2 area)
        => new(area) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(StaticTimerEffect), Timer = mesh };

    private static TriggerInstance CreateRoomTimerTrigger(Room target, RectangleInt2 area)
        => new(area) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(RoomTimerEffect), Timer = target };

    private static Level SaveAndLoad(Level level)
    {
        string path = Path.Combine(Path.GetTempPath(), "trigger-references-" + Guid.NewGuid().ToString("N") + ".prj2");

        try
        {
            Prj2Writer.SaveToPrj2(path, level);

            return Prj2Loader.LoadFromPrj2(path, null, CancellationToken.None,
                new Prj2Loader.Settings { IgnoreWads = true, IgnoreTextures = true, IgnoreSoundsCatalogs = true });
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Runs the floor data of the compiler for one flat sector, with the room table of the level. The compiler has no entry point for it.
    private static List<ushort> BuildFloorData(Level level, Room room, VectorInt2 position)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

        using var compiler = new LevelCompilerClassicTR(level, Path.Combine(Path.GetTempPath(), "trigger-references.tr4"), new ProgressReporterSimple());
        var remapping = (Dictionary<Room, int>)(typeof(LevelCompilerClassicTR).GetField("_roomRemapping", flags)?.GetValue(compiler)
            ?? throw new InvalidOperationException("The room table of the compiler was not found; the test has to follow the change."));
        var build = typeof(LevelCompilerClassicTR).GetMethod("BuildFloorDataForSector", flags)
            ?? throw new InvalidOperationException("BuildFloorDataForSector was not found; the test has to follow the change.");
        var shapeType = typeof(LevelCompilerClassicTR).GetNestedType("RoomSectorShape", flags)
            ?? throw new InvalidOperationException("RoomSectorShape was not found; the test has to follow the change.");
        var sector = room.Sectors[position.X, position.Y];
        var floor = Activator.CreateInstance(shapeType, sector, true, Room.RoomConnectionType.NoPortal, false);
        var ceiling = Activator.CreateInstance(shapeType, sector, false, Room.RoomConnectionType.NoPortal, false);
        var floorData = new List<ushort>();

        foreach (var existing in level.ExistingRooms)
            remapping.Add(existing, remapping.Count);

        try
        {
            build.Invoke(compiler, [room, sector, position, floor, ceiling, floorData, new List<byte>()]);
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
        }

        return floorData;
    }

    [TestMethod]
    public void TheTriggersPointingAtObjectsAndRoomsAreFoundWhereverTheyAre()
    {
        var (level, room) = CreateLevel();
        var other = AddRoom(level, "Other");
        var mesh = AddStatic(level, room, 1);
        var byTimer = AddTrigger(level, other, CreateStaticTimerTrigger(mesh, new RectangleInt2(2, 2, 2, 2)));
        var byRoom = AddTrigger(level, room, CreateRoomTimerTrigger(other, new RectangleInt2(3, 3, 3, 3)));
        var unrelated = AddTrigger(level, room, new TriggerInstance(new RectangleInt2(4, 4, 4, 4)) { TargetType = TriggerTargetType.FinishLevel });

        var found = level.FindTriggersPointingAt([mesh], [other]);

        CollectionAssert.AreEquivalent(new[] { byTimer, byRoom }, found.ToList());
        Assert.IsFalse(found.Contains(unrelated));
    }

    [TestMethod]
    public void ReplacingARoomPointsEveryParameterThatHoldsItAtTheOtherRoom()
    {
        var (level, room) = CreateLevel();
        var merged = AddRoom(level, "Merged");
        var kept = AddRoom(level, "Kept");
        var other = AddRoom(level, "Other");
        var trigger = AddTrigger(level, room, new TriggerInstance(new RectangleInt2(1, 1, 1, 1))
        {
            TargetType = TriggerTargetType.FlipMap,
            Target = merged,
            Timer = other,
            Extra = merged
        });
        var unrelated = AddTrigger(level, other, CreateRoomTimerTrigger(other, new RectangleInt2(1, 1, 1, 1)));

        var changed = level.ReplaceRoomReferences(new Dictionary<Room, Room> { [merged] = kept });

        CollectionAssert.AreEqual(new[] { room }, changed);
        Assert.AreSame(kept, trigger.Target);
        Assert.AreSame(other, trigger.Timer);
        Assert.AreSame(kept, trigger.Extra);
        Assert.AreSame(other, unrelated.Timer);
    }
}
