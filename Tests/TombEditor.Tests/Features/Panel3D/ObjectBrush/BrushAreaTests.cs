using System.Numerics;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Panel3D.ObjectBrush;

/// <summary>What lies under the object brush, how many objects it takes and where they can go.</summary>
[TestClass]
public sealed class BrushAreaTests
{
    private const float Sector = Level.SectorSizeUnit;

    [TestMethod]
    [DataRow(ObjectBrushShape.Circle, 1.0f, 0.0f, true)]
    [DataRow(ObjectBrushShape.Circle, 0.8f, 0.8f, false)]
    [DataRow(ObjectBrushShape.Square, 0.8f, 0.8f, true)]
    [DataRow(ObjectBrushShape.Square, 1.0f, -1.0f, true)]
    [DataRow(ObjectBrushShape.Square, 1.1f, 0.0f, false)]
    public void ThePlacesUpToTheEdgeAreInTheArea(ObjectBrushShape shape, float x, float z, bool isInside)
    {
        var area = new BrushArea(new Vector2(3000.0f, 5000.0f), Sector, shape);
        Vector2 place = area.Center + new Vector2(x, z) * Sector;

        Assert.AreEqual(isInside, area.Contains(place));
        Assert.AreEqual(isInside ? 2 : 1, area.Count([area.Center, place]));
    }

    [TestMethod]
    [DataRow(ObjectBrushShape.Circle, 1.0f, 2.0f, 6)]
    [DataRow(ObjectBrushShape.Square, 1.0f, 2.0f, 8)]
    [DataRow(ObjectBrushShape.Square, 0.5f, 0.01f, 1)]
    public void TheAreaTakesTheDensityForEachOfItsSectors_AndOneObjectAtLeast(ObjectBrushShape shape, float radius, float density, int count)
        => Assert.AreEqual(count, BrushArea.GetObjectCount(radius * Sector, density, shape));

    // The box is 200 wide and 1000 deep, and its middle is not at the place of the object.
    [TestMethod]
    [DataRow(ObjectBrushShape.Circle, 0.0f, 1.0f, 0.0f, 1690.0f, true, DisplayName = "The box reaches back into the circle")]
    [DataRow(ObjectBrushShape.Circle, 0.0f, 1.0f, 0.0f, 1710.0f, false, DisplayName = "The box ends before the circle")]
    [DataRow(ObjectBrushShape.Circle, 180.0f, 1.0f, 0.0f, 1310.0f, false, DisplayName = "Turned around, the shorter side looks at the circle")]
    [DataRow(ObjectBrushShape.Circle, 180.0f, 1.0f, 0.0f, 1290.0f, true, DisplayName = "Turned around, the shorter side reaches the circle")]
    [DataRow(ObjectBrushShape.Circle, 0.0f, 2.0f, 0.0f, 2390.0f, true, DisplayName = "The scale makes the box longer")]
    [DataRow(ObjectBrushShape.Square, 0.0f, 1.0f, 1090.0f, 0.0f, true, DisplayName = "The box reaches into the square with its side")]
    [DataRow(ObjectBrushShape.Square, 0.0f, 1.0f, 1110.0f, 0.0f, false, DisplayName = "The box is beside the square")]
    [DataRow(ObjectBrushShape.Square, 270.0f, 1.0f, 1690.0f, 0.0f, false, DisplayName = "Turned by a quarter, the longer side looks away from the square")]
    [DataRow(ObjectBrushShape.Square, 90.0f, 1.0f, 1690.0f, 0.0f, true, DisplayName = "Turned by a quarter, the longer side reaches the square")]
    public void AnObjectIsInTheAreaWhenItsBoxReachesIn(ObjectBrushShape shape, float rotation, float scale, float x, float z, bool isInside)
    {
        var area = new BrushArea(new Vector2(4000.0f), 1000.0f, shape);
        var box = new BoundingBox(new Vector3(-100.0f, -500.0f, -700.0f), new Vector3(100.0f, 0.0f, 300.0f));

        Assert.AreEqual(isInside, area.Touches(area.Center + new Vector2(x, z), rotation, scale, box));
    }

    [TestMethod]
    public void WithoutABoxOnlyThePlaceOfTheObjectCounts()
    {
        var area = new BrushArea(default, 1000.0f, ObjectBrushShape.Circle);

        Assert.IsTrue(area.Touches(new Vector2(999.0f, 0.0f), 0.0f, 1.0f, null));
        Assert.IsFalse(area.Touches(new Vector2(1001.0f, 0.0f), 0.0f, 1.0f, null));
    }

    [TestMethod]
    [DataRow(ObjectBrushShape.Circle)]
    [DataRow(ObjectBrushShape.Square)]
    public void EachCellOfTheAreaGetsOnePlaceAtMost(ObjectBrushShape shape)
    {
        var area = new BrushArea(new Vector2(6.0f * Sector), 2.0f * Sector, shape);
        Vector2[] places = [.. area.Scatter(4.0f, new Random(1))];
        float cell = BrushArea.GetCellSize(4.0f);

        Assert.AreEqual(Sector * 0.5f, cell);
        Assert.IsTrue(places.Length > 30, $"{places.Length} places.");
        Assert.IsTrue(Array.TrueForAll(places, area.Contains));
        Assert.AreEqual(places.Length, places.Select(place => (MathF.Floor(place.X / cell), MathF.Floor(place.Y / cell))).Distinct().Count());
        CollectionAssert.AreEqual(places, area.Scatter(4.0f, new Random(1)).ToArray());
        Assert.AreEqual(0, area.Scatter(0.0f, new Random(1)).Count());
    }

    [TestMethod]
    public void OnlyAPlaceNearerThanTheDistanceIsNear()
    {
        List<Vector2> others = [new(0.0f, 0.0f), new(100.0f, 0.0f)];

        Assert.IsTrue(BrushArea.IsNear(new Vector2(100.0f, 9.0f), others, 100.0f));
        Assert.IsFalse(BrushArea.IsNear(new Vector2(100.0f, 10.0f), others, 100.0f));
    }
}
