using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The baking of room lighting (<see cref="RoomGeometry"/>): computing the vertex colors into a span of its own gives exactly what a relight stores, and leaves the
/// colors of the room alone, so an estimate of the light reads the baking itself without changing what the editor shows.
/// </summary>
[TestClass]
public sealed class RoomGeometryTests
{
    [TestMethod]
    public void TheVertexColorsComputedApartAreWhatARelightStores_AndTheRoomKeepsItsOwn()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);

        hall.Walls(new RectangleInt2(3, 2, 3, 2)).FloorSlope(new RectangleInt2(1, 1, 2, 1), Direction.PositiveX, 256);
        hall.Add(new LightInstance(LightType.Point) { Position = new Vector3(1536.0f, 768.0f, 1536.0f), Color = new Vector3(1.0f, 0.6f, 0.3f) });
        hall.Add(new LightInstance(LightType.Sun) { Position = new Vector3(3072.0f, 1024.0f, 2560.0f), RotationX = -40.0f, RotationY = 120.0f, Intensity = 0.3f });
        hall.Add(new LightInstance(LightType.Spot) { Position = new Vector3(4096.0f, 1536.0f, 3072.0f), RotationX = -70.0f });
        builder.Build();

        RoomGeometry geometry = hall.Room.RoomGeometry;
        Vector3[] before = [.. geometry.VertexColors];
        var apart = new Vector3[geometry.VertexPositions.Count];

        geometry.CalculateVertexColors(hall.Room, highQuality: false, apart);

        CollectionAssert.AreEqual(before, geometry.VertexColors, "Computing the colors apart leaves the colors of the room as they were.");

        hall.Room.RebuildLighting(highQualityLighting: false);

        CollectionAssert.AreEqual(geometry.VertexColors, apart, "A relight stores the colors that are computed apart.");
        CollectionAssert.AreNotEqual(before, apart, "The lights change the colors of a room that was built without them.");
    }

    [TestMethod]
    public void ASplitOfAWallInAnOpeningShowsOnlyWhileTheSectorBehindHasNone()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder west = builder.AddRoom("West", 6, 5);
        RoomBuilder east = builder.AddRoom("East", 6, 5, new VectorInt3(4, 0, 0));

        west.Portal(new RectangleInt2(5, 2, 5, 2), PortalDirection.WallPositiveX, east.Room);
        builder.Build();

        Sector wall = west.Room.Sectors[5, 2];
        Sector behind = east.Room.Sectors[1, 2];

        for (var edge = SectorEdge.XnZp; edge < SectorEdge.Count; edge++)
            behind.Ceiling.SetHeight(edge, Room.DefaultHeight - 1024);

        wall.ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight - 256));
        CollectionAssert.AreEqual(new[] { Room.DefaultHeight - 256 }, DrawnSplits(), "The split of the wall itself.");

        behind.ExtraCeilingSplits.Add(new SectorSplit(Room.DefaultHeight - 512));
        CollectionAssert.AreEqual(new[] { Room.DefaultHeight - 512 }, DrawnSplits(), "The split of the sector behind.");

        // The heights between the ends of the wall above the opening at which a face of it ends.
        int[] DrawnSplits()
        {
            west.Room.BuildGeometry();

            VertexRange range = west.Room.RoomGeometry.VertexRangeLookup.First(static face => face.Key.Position == new VectorInt2(5, 2) && face.Key.Face == SectorFace.Wall_NegativeX_WS).Value;

            return [.. Enumerable.Range(range.Start, range.Count).Select(vertex => (int)west.Room.RoomGeometry.VertexPositions[vertex].Y).Distinct().Where(static y => y > Room.DefaultHeight - 1024 && y < Room.DefaultHeight)];
        }
    }

    [TestMethod]
    [DataRow(0.25f)]
    [DataRow(2.0f)]
    public void PickingUsesPhysicalDistanceAndIncludesHitsAtTheLimit(float speed)
    {
        var level = Level.CreateSimpleLevel();
        var geometry = new RoomGeometry();
        geometry.Build(new Room(level, 40, 40, Vector3.One));
        var ray = new Ray(new Vector3(4 * Level.SectorSizeUnit, 500.0f, 4 * Level.SectorSizeUnit), -Vector3.UnitY * speed);

        Assert.IsNull(geometry.RayIntersectsGeometry(ray, 499.0f));
        var hit = geometry.RayIntersectsGeometry(ray, 500.0f);
        Assert.IsNotNull(hit);
        Assert.AreEqual(new VectorInt2(4, 4), hit.Value.Pos);
        Assert.AreEqual(500.0f, hit.Value.Distance);
    }

    [TestMethod]
    public void PickingSharedEdgesKeepsSectorOrderAcrossRoomRebuilds()
    {
        var level = Level.CreateSimpleLevel();
        var geometry = new RoomGeometry();
        var small = new Room(level, 10, 10, Vector3.One);
        var large = new Room(level, 40, 40, Vector3.One);
        var edge = new Ray(new Vector3(4 * Level.SectorSizeUnit, 500.0f, 4 * Level.SectorSizeUnit), -Vector3.UnitY);
        var outside = new Ray(edge.Position + Vector3.UnitX * 20 * Level.SectorSizeUnit, edge.Direction);

        geometry.Build(small);
        var hit = geometry.RayIntersectsGeometry(edge);
        Assert.IsNotNull(hit);
        Assert.AreEqual(new VectorInt2(4, 4), hit.Value.Pos);
        Assert.AreEqual(SectorFace.Floor, hit.Value.Face);
        Assert.AreEqual(500.0f, hit.Value.Distance);
        Assert.AreEqual(0.0f, hit.Value.VerticalCoord);
        Assert.IsNull(geometry.RayIntersectsGeometry(outside));

        geometry.Build(large);
        var expanded = geometry.RayIntersectsGeometry(outside);
        Assert.IsNotNull(expanded);
        Assert.AreEqual(new VectorInt2(24, 4), expanded.Value.Pos);

        geometry.Build(small);
        Assert.IsNull(geometry.RayIntersectsGeometry(outside));
        Assert.AreEqual(hit, geometry.RayIntersectsGeometry(edge));
    }
}
