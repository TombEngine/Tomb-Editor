using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Analysis.Statistics;

/// <summary>
/// The objects of a room as the statistics bar counts them: AI objects are no moveables, lights that are switched off do not count, effect lights and lights that do
/// not light moveables are no dynamic lights, a flyby camera is not a camera, and the triggers of the sectors count.
/// </summary>
[TestClass]
public class ObjectCountsTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void ARoomCountsWhatTheEnginesCountAgainstTheirLimits()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        Room room = level.Rooms[0];
        uint aiGuard = MoveableId(TRVersion.Game.TR4, "AI_GUARD");

        room.AddObject(level, new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = Center(1, 1) });
        room.AddObject(level, new MoveableInstance { WadObjectId = new WadMoveableId(aiGuard), Position = Center(2, 1) });
        room.AddObject(level, new StaticInstance { Position = Center(3, 1) });
        room.AddObject(level, new LightInstance(LightType.Point) { Position = Center(1, 2) });
        room.AddObject(level, new LightInstance(LightType.Point) { Position = Center(2, 2), IsDynamicallyUsed = false });
        room.AddObject(level, new LightInstance(LightType.Effect) { Position = Center(3, 2) });
        room.AddObject(level, new LightInstance(LightType.Point) { Position = Center(4, 2), Enabled = false });
        room.AddObject(level, new CameraInstance { Position = Center(1, 3) });
        room.AddObject(level, new FlybyCameraInstance { Position = Center(2, 3) });
        room.AddObject(level, new TriggerInstance(new RectangleInt2(1, 4, 1, 4)));

        ObjectCounts counts = ObjectCounts.Of(room, level.Settings.GameVersion);

        Assert.AreEqual(new ObjectCounts(Moveables: 1, Statics: 1, Triggers: 1, Lights: 3, DynamicLights: 1, Cameras: 1, Flybys: 1), counts);
    }

    [TestMethod]
    public void TheCountsOfTwoRoomsAddUp_AndARoomWithoutObjectsCountsNone()
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TR4);
        var first = new ObjectCounts(1, 2, 3, 4, 5, 6, 7);
        var second = new ObjectCounts(10, 20, 30, 40, 50, 60, 70);

        Assert.AreEqual(ObjectCounts.None, ObjectCounts.Of(level.Rooms[0], level.Settings.GameVersion));
        Assert.AreEqual(new ObjectCounts(11, 22, 33, 44, 55, 66, 77), first + second);
    }

    private static Vector3 Center(int x, int z)
        => new((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit);

    private static uint MoveableId(TRVersion.Game version, string name)
    {
        uint? id = TrCatalog.GetItemIndex(version, name, out bool isMoveable);

        Assert.IsTrue(id.HasValue && isMoveable, name + " is a moveable of the catalog of " + version + ".");

        return id.Value;
    }
}
