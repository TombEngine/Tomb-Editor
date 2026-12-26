using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;

namespace TombLib.Tests.LevelData.Analysis.Portals;

/// <summary>
/// The rooms that Add portal offers (<see cref="PortalCandidates"/>): a wall portal only to a room whose facing wall lies right behind the wall, where the portal code can put the other side;
/// a floor or ceiling portal to a room above or below.
/// </summary>
[TestClass]
public class PortalCandidatesTests
{
    private const int Size = Room.DefaultRoomDimensions;
    private const int HallX = 40;
    private const int HallZ = 40;

    [TestMethod]
    [DataRow(PortalDirection.WallPositiveX)]
    [DataRow(PortalDirection.WallNegativeX)]
    [DataRow(PortalDirection.WallPositiveZ)]
    [DataRow(PortalDirection.WallNegativeZ)]
    public void AWallPortalIsOffered_WhenTheRoomsOverlapByTheirTwoWallRows_AndThePortalCodeTakesIt(PortalDirection wall)
    {
        (Level level, Room hall, Room neighbor, RectangleInt2 area) = CreateLevel(wall, overlap: 2);

        CollectionAssert.Contains(PortalCandidates.Find(level, hall, area), Tuple.Create(wall, neighbor));

        hall.AddObject(level, new PortalInstance(area, wall, neighbor));

        Assert.AreEqual(1, neighbor.Portals.Count(portal => portal.AdjoiningRoom == hall && portal.Direction == PortalInstance.GetOppositeDirection(wall)));
    }

    [TestMethod]
    [DataRow(PortalDirection.WallPositiveX, 1, DisplayName = "+X, the two walls on one row")]
    [DataRow(PortalDirection.WallPositiveX, 3, DisplayName = "+X, a row of sectors between the walls")]
    [DataRow(PortalDirection.WallNegativeX, 1, DisplayName = "-X, the two walls on one row")]
    [DataRow(PortalDirection.WallNegativeX, 3, DisplayName = "-X, a row of sectors between the walls")]
    [DataRow(PortalDirection.WallPositiveZ, 1, DisplayName = "+Z, the two walls on one row")]
    [DataRow(PortalDirection.WallPositiveZ, 3, DisplayName = "+Z, a row of sectors between the walls")]
    [DataRow(PortalDirection.WallNegativeZ, 1, DisplayName = "-Z, the two walls on one row")]
    [DataRow(PortalDirection.WallNegativeZ, 3, DisplayName = "-Z, a row of sectors between the walls")]
    public void AWallPortalIsNotOffered_WhenTheFacingWallIsNotRightBehindTheWall(PortalDirection wall, int overlap)
    {
        (Level level, Room hall, Room neighbor, RectangleInt2 area) = CreateLevel(wall, overlap);

        Assert.IsFalse(PortalCandidates.Find(level, hall, area).Any(candidate => candidate.Item2 == neighbor));
    }

    [TestMethod]
    [DataRow(PortalDirection.WallPositiveX)]
    [DataRow(PortalDirection.WallNegativeX)]
    [DataRow(PortalDirection.WallPositiveZ)]
    [DataRow(PortalDirection.WallNegativeZ)]
    public void AWallPortalIsNotOffered_WhereItWouldCutACornerOfTheOtherRoom(PortalDirection wall)
    {
        (Level level, Room hall, Room first, _) = CreateLevel(wall, overlap: 2);
        bool isAlongX = wall is PortalDirection.WallPositiveZ or PortalDirection.WallNegativeZ;
        int middle = Size / 2;

        // Two neighbors side by side behind the wall: they share their two wall columns in the middle of it.
        VectorInt3 along = isAlongX ? new VectorInt3(1, 0, 0) : new VectorInt3(0, 0, 1);
        VectorInt3 behind = first.Position;
        var second = new Room(level, Size, Size, Vector3.Zero, "Second") { Position = behind + along * middle };

        first.Position = behind - along * (Size - 2 - middle);
        level.AssignRoomToFree(second);

        CollectionAssert.AreEqual(new[] { Tuple.Create(wall, first) }, PortalCandidates.Find(level, hall, Columns(middle, middle)), "The corner of the second room.");
        CollectionAssert.AreEqual(new[] { Tuple.Create(wall, second) }, PortalCandidates.Find(level, hall, Columns(middle + 1, middle + 1)), "The corner of the first room.");
        Assert.AreEqual(0, PortalCandidates.Find(level, hall, Columns(middle, middle + 1)).Count, "A corner of both.");
        CollectionAssert.AreEqual(new[] { Tuple.Create(wall, first) }, PortalCandidates.Find(level, hall, Columns(middle - 1, middle)));

        RectangleInt2 Columns(int from, int to) => wall switch
        {
            PortalDirection.WallPositiveX => new RectangleInt2(Size - 1, from, Size - 1, to),
            PortalDirection.WallNegativeX => new RectangleInt2(0, from, 0, to),
            PortalDirection.WallPositiveZ => new RectangleInt2(from, Size - 1, to, Size - 1),
            _ => new RectangleInt2(from, 0, to, 0)
        };
    }

    [TestMethod]
    public void AFloorOrCeilingPortalIsOffered_ToARoomAboveOrBelow()
    {
        Level level = Level.CreateSimpleLevel();
        Room hall = level.Rooms[0];
        var upper = new Room(level, 6, 6, Vector3.Zero, "Upper") { Position = new VectorInt3(2, Room.DefaultHeight, 2) };

        level.AssignRoomToFree(upper);

        var area = new RectangleInt2(4, 4, 5, 5);

        CollectionAssert.AreEqual(new[] { Tuple.Create(PortalDirection.Ceiling, upper) }, PortalCandidates.Find(level, hall, area));
        CollectionAssert.AreEqual(new[] { Tuple.Create(PortalDirection.Floor, hall) }, PortalCandidates.Find(level, upper, new RectangleInt2(2, 2, 3, 3)));
    }

    // A hall and a neighbor of the same size beside the wall, overlapping it by the given number of sector rows; the area is the wall of the hall without its corners.
    private static (Level Level, Room Hall, Room Neighbor, RectangleInt2 Area) CreateLevel(PortalDirection wall, int overlap)
    {
        Level level = Level.CreateSimpleLevel();
        Room hall = level.Rooms[0];

        hall.Position = new VectorInt3(HallX, 0, HallZ);

        int offset = Size - overlap;
        (VectorInt3 position, RectangleInt2 area) = wall switch
        {
            PortalDirection.WallPositiveX => (new VectorInt3(HallX + offset, 0, HallZ), new RectangleInt2(Size - 1, 1, Size - 1, Size - 2)),
            PortalDirection.WallNegativeX => (new VectorInt3(HallX - offset, 0, HallZ), new RectangleInt2(0, 1, 0, Size - 2)),
            PortalDirection.WallPositiveZ => (new VectorInt3(HallX, 0, HallZ + offset), new RectangleInt2(1, Size - 1, Size - 2, Size - 1)),
            PortalDirection.WallNegativeZ => (new VectorInt3(HallX, 0, HallZ - offset), new RectangleInt2(1, 0, Size - 2, 0)),
            _ => throw new ArgumentOutOfRangeException(nameof(wall))
        };

        var neighbor = new Room(level, Size, Size, Vector3.Zero, "Neighbor") { Position = position };

        level.AssignRoomToFree(neighbor);

        return (level, hall, neighbor, area);
    }
}
