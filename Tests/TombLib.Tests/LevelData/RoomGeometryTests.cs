using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData;

[TestClass]
public sealed class RoomGeometryTests
{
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
