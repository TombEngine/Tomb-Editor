using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Collision;

namespace TombLib.Tests.LevelData.Compilers.Collision;

/// <summary>The room that the corner of a room leads to in a TombEngine level, where a portal is open on one or both sides of the corner.</summary>
[TestClass]
public sealed class TombEngineWallNeighborsTests
{
    [TestMethod]
    [DataRow(PortalOpacity.None, PortalOpacity.None, "Behind")]
    [DataRow(PortalOpacity.SolidFaces, PortalOpacity.None, "Left")]
    [DataRow(PortalOpacity.None, PortalOpacity.SolidFaces, "Behind")]
    [DataRow(PortalOpacity.SolidFaces, PortalOpacity.SolidFaces, null)]
    public void ACornerLeadsThroughTheOpenPortalBesideItOnXFirst(PortalOpacity behindOpacity, PortalOpacity leftOpacity, string? expected)
    {
        Room? room = null;

        // Four rooms around one corner. The two beside the room open to the last one, so the corner is open on both ways.
        CompileLevels.Build(builder =>
        {
            RoomBuilder first = builder.AddRoom("Room", 6, 6);
            RoomBuilder behind = builder.AddRoom("Behind", 6, 6, new VectorInt3(0, 0, -4));
            RoomBuilder left = builder.AddRoom("Left", 6, 6, new VectorInt3(-4, 0, 0));
            RoomBuilder last = builder.AddRoom("Last", 6, 6, new VectorInt3(-4, 0, -4));

            first.Portal(new RectangleInt2(1, 0, 4, 0), PortalDirection.WallNegativeZ, behind.Room, behindOpacity);
            first.Portal(new RectangleInt2(0, 1, 0, 4), PortalDirection.WallNegativeX, left.Room, leftOpacity);
            behind.Portal(new RectangleInt2(0, 1, 0, 4), PortalDirection.WallNegativeX, last.Room);
            left.Portal(new RectangleInt2(1, 0, 4, 0), PortalDirection.WallNegativeZ, last.Room);

            room = first.Room;
        }, TRVersion.Game.TombEngine);

        Assert.AreEqual(expected, TombEngineWallNeighbors.RoomBehindCorner(room!, new VectorInt2(0, 0))?.Name);
        Assert.IsNull(TombEngineWallNeighbors.RoomBehindCorner(room!, new VectorInt2(1, 0)), "Only a corner of the room leads through a portal beside it.");
    }
}
