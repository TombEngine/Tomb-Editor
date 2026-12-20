using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData;

/// <summary>
/// The baking of room lighting (<see cref="RoomGeometry"/>): computing the vertex colors into a span of its own gives exactly what a relight stores, and leaves the
/// colors of the room alone, so an estimate of the light reads the baking itself without changing what the editor shows.
/// </summary>
[TestClass]
public class RoomGeometryTests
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
}
