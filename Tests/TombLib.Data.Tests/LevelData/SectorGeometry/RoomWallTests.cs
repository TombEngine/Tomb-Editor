using System.Numerics;
using TestSupport;
using TombLib.Data.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData.SectorGeometry;

/// <summary>
/// The walls that real rooms draw. The four sides of a sector have code of their own, so a room that is turned has to draw the same walls, turned; and a wall seen through a portal is
/// the wall that one room would draw there. The rooms are random, with slopes, extra splits, walls, diagonal walls and diagonal steps, always from the same seeds.
/// </summary>
[TestClass]
public class RoomWallTests
{
    private const int LevelOffset = 40;
    private const int LastSector = RandomRooms.Size - 1;

    // Two rooms that share a wall portal overlap by two sectors: the border wall of each is the last inner row of the other.
    private const int PortalOffset = RandomRooms.Size - 2;

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void ATurnedRoomDrawsTheSameWallsTurned(int quarterTurns)
    {
        var rooms = new RandomRooms(seed: 7, maxSplits: 3);
        var turn = new RectTransformation { QuadrantRotation = quarterTurns };
        int walls = 0;

        for (int count = 0; count < 60; count++)
        {
            Level level = Level.CreateSimpleLevel();
            (Room room, Room other) = CreateRoomsWithPortal(level, rooms);
            Room[] before = [room, other];
            List<string>[] expected = [.. before.Select(plain => WallsOf(plain, turn))];
            IReadOnlyList<Room> turned = level.TransformRooms(before, turn);

            for (int i = 0; i < before.Length; i++)
            {
                turned[i].BuildGeometry();
                CollectionAssert.AreEquivalent(expected[i], WallsOf(turned[i], default), DescribeAll(before));
                walls += expected[i].Count;
            }
        }

        Assert.IsTrue(walls > 1000, "The rooms have walls to compare.");
    }

    [TestMethod]
    public void AWallBehindAPortalIsTheWallThatOneRoomWouldHaveThere()
    {
        var rooms = new RandomRooms(seed: 11, maxSplits: 3);
        int walls = 0;

        for (int count = 0; count < 150; count++)
        {
            Level level = Level.CreateSimpleLevel();
            (Room room, Room other) = CreateRoomsWithPortal(level, rooms);
            Room both = Join(level, room, other);

            for (int x = 1; x < LastSector; x++)
            {
                var border = new VectorInt2(x, 0);
                var behind = new VectorInt2(x, PortalOffset);

                List<string> expected = PointsOf(both, RoomWalls.FacesOf(both, behind, Direction.PositiveZ));
                List<string> actual = PointsOf(room, RoomWalls.FacesOf(room, border, Direction.PositiveZ));

                CollectionAssert.AreEquivalent(expected, actual, $"The wall at x = {x}. {DescribeAll(room, other)}");
                walls += expected.Count;
            }
        }

        Assert.IsTrue(walls > 100, "The rooms have walls behind the portal.");
    }

    [TestMethod]
    [DataRow(PortalOpacity.SolidFaces)]
    [DataRow(PortalOpacity.TraversableFaces)]
    public void ATexturedPortalIsCoveredFromTheFloorToTheCeiling(PortalOpacity opacity)
    {
        var rooms = new RandomRooms(seed: 13, maxSplits: 3);
        int walls = 0;

        for (int count = 0; count < 150; count++)
        {
            (Room room, Room _) = CreateRoomsWithPortal(Level.CreateSimpleLevel(), rooms, opacity);

            for (int x = 1; x < LastSector; x++)
            {
                var border = new VectorInt2(x, 0);
                string? fault = RoomWalls.FindFaultOfSide(room, border, Direction.PositiveZ);

                Assert.IsNull(fault, fault);
                walls += RoomWalls.FacesOf(room, border, Direction.PositiveZ).Count;
            }
        }

        Assert.IsTrue(walls > 300, "The portals have faces.");
    }

    [TestMethod]
    public void TheWallsOfARoomAreCoveredExactly()
    {
        var rooms = new RandomRooms(seed: 17, maxSplits: 3);

        for (int count = 0; count < 400; count++)
        {
            Room room = rooms.Create(Level.CreateSimpleLevel(), LevelOffset, LevelOffset);
            room.BuildGeometry();

            AssertNoFaults(room);
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AStepWhoseHalvesCrossHasAWallOnBothSidesOfTheCrossing(bool isFloor)
    {
        foreach (DiagonalSplit split in new[] { DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn })
        {
            foreach (int turned in new[] { 1, -1 })
            {
                var room = new Room(Level.CreateSimpleLevel(), 3, 3, Vector3.One, "Room", (short)(16 * Level.FullClickHeight));
                Sector sector = room.Sectors[1, 1];
                ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
                int main = isFloor ? 4 * Level.FullClickHeight : 12 * Level.FullClickHeight;

                surface.SetHeight(main);
                surface.DiagonalSplit = split;
                surface.SetStepDiagonal(main - (turned * 2 * Level.FullClickHeight), main + (turned * 2 * Level.FullClickHeight));
                room.BuildGeometry();

                List<DrawnFace> faces = RoomWalls.FacesOf(room, new VectorInt2(1, 1), Direction.Diagonal);
                SectorFace[] expected = isFloor
                    ? [SectorFace.Wall_Diagonal_QA, SectorFace.Wall_Diagonal_QA_Reverse]
                    : [SectorFace.Wall_Diagonal_WS, SectorFace.Wall_Diagonal_WS_Reverse];

                CollectionAssert.AreEquivalent(expected, faces.Select(static face => face.Face).ToArray(), $"{split}, {turned}");

                // The halves cross in the middle of the sector, and both faces end there.
                var middle = new Vector3(1.5f * Level.SectorSizeUnit, main, 1.5f * Level.SectorSizeUnit);
                Assert.IsTrue(faces.All(face => face.Points.Contains(middle)), $"{split}, {turned}");
                AssertNoFaults(room);
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AFlatStepHalfPastASlopedMainHalfIsDrawnAsOldRoomsHoldIt_UntilAnEditGivesItHeightsOfItsOwn(bool isFloor)
    {
        var room = new Room(Level.CreateSimpleLevel(), 3, 3, Vector3.One, "Room", (short)(16 * Level.FullClickHeight));
        Sector sector = room.Sectors[1, 1];
        ref SectorSurface surface = ref isFloor ? ref sector.Floor : ref sector.Ceiling;
        SectorFace reverse = isFloor ? SectorFace.Wall_Diagonal_QA_Reverse : SectorFace.Wall_Diagonal_WS_Reverse;

        surface.SetHeight(8 * Level.FullClickHeight);
        surface.DiagonalSplit = DiagonalSplit.XnZp;
        surface.XnZn = 10 * Level.FullClickHeight;
        surface.XpZp = 6 * Level.FullClickHeight;
        room.BuildGeometry();

        Assert.IsTrue(surface.HalvesCross && !surface.StepHalfDetached, "The test needs a flat step half that crosses the main half.");
        Assert.IsFalse(RoomWalls.FacesOf(room, new VectorInt2(1, 1), Direction.Diagonal).Any(face => face.Face == reverse));

        sector.FixHeights(isFloor ? SectorVerticalPart.QA : SectorVerticalPart.WS);
        room.BuildGeometry();

        Assert.AreEqual((8 * Level.FullClickHeight, 8 * Level.FullClickHeight), surface.GetStepDiagonal(), "The shape stays.");
        Assert.AreEqual(1, RoomWalls.FacesOf(room, new VectorInt2(1, 1), Direction.Diagonal).Count(face => face.Face == reverse));
        AssertNoFaults(room);
    }

    [TestMethod]
    public void TheWallsOfARoomWithAPortalAreCoveredExactly()
    {
        var rooms = new RandomRooms(seed: 19, maxSplits: 3);

        for (int count = 0; count < 300; count++)
        {
            (Room room, Room other) = CreateRoomsWithPortal(Level.CreateSimpleLevel(), rooms, (PortalOpacity)(count % 3));

            AssertNoFaults(room);
            AssertNoFaults(other);
        }
    }

    // The walls of a room with their corners in the order they are drawn, turned with the room.
    private static List<string> WallsOf(Room room, RectTransformation turn)
    {
        var walls = new List<string>();

        foreach ((SectorFaceIdentity identity, VertexRange range) in room.RoomGeometry.VertexRangeLookup)
        {
            if (!identity.Face.IsWall())
                continue;

            string points = string.Join(" ", Enumerable.Range(range.Start, range.Count).Select(index =>
            {
                Vector3 point = turn.TransformVec3(room.RoomGeometry.VertexPositions[index], RandomRooms.Size * Level.SectorSizeUnit, RandomRooms.Size * Level.SectorSizeUnit);

                // The point where the halves of a step cross is a fraction, which a turn rounds in another place.
                return FormattableString.Invariant($"({point.X:0.#}, {point.Y:0.#}, {point.Z:0.#})");
            }));

            walls.Add($"{identity.Face.GetVertical()} {points}");
        }

        return walls;
    }

    private static List<string> PointsOf(Room room, List<DrawnFace> faces)
        => [.. faces.Select(face => $"{face.Face}: {string.Join(" ", face.Points.Select(point => point + room.WorldPos))}")];

    // A room and the one behind its border wall at Z = 0, with a portal between them.
    private static (Room Room, Room Other) CreateRoomsWithPortal(Level level, RandomRooms rooms, PortalOpacity opacity = PortalOpacity.None)
    {
        Room room = rooms.Create(level, LevelOffset, LevelOffset);
        Room other = rooms.Create(level, LevelOffset, LevelOffset - PortalOffset);

        for (int x = 1; x < LastSector; x++)
        {
            room.Sectors[x, 0].ExtraFloorSplits.Clear();
            room.Sectors[x, 0].ExtraCeilingSplits.Clear();
        }

        room.AddObject(level, new PortalInstance(new RectangleInt2(1, 0, LastSector - 1, 0), PortalDirection.WallNegativeZ, other) { Opacity = opacity });

        foreach (Room built in new[] { room, other })
            built.BuildGeometry();

        return (room, other);
    }

    // One room with the inner sectors of both rooms.
    private static Room Join(Level level, Room room, Room other)
    {
        var both = new Room(level, RandomRooms.Size, RandomRooms.Size + PortalOffset, Vector3.One) { Position = other.Position };

        for (int x = 1; x < LastSector; x++)
        {
            for (int z = 1; z < LastSector; z++)
            {
                both.Sectors[x, z] = other.Sectors[x, z].Clone();
                both.Sectors[x, z + PortalOffset] = room.Sectors[x, z].Clone();
            }
        }

        both.BuildGeometry();
        return both;
    }

    private static string DescribeAll(params Room[] rooms)
    {
        return string.Join("\n", rooms.SelectMany(static room => Enumerable.Range(0, RandomRooms.Size * RandomRooms.Size).Select(index =>
        {
            int x = index / RandomRooms.Size, z = index % RandomRooms.Size;
            return $"{room.Name} at {room.Position}, sector ({x}, {z}): {SectorText.Describe(room.Sectors[x, z])}";
        })));
    }

    private static void AssertNoFaults(Room room)
    {
        List<string> faults = RoomWalls.FindFaults(room);
        Assert.AreEqual(0, faults.Count, string.Join("\n", faults));
    }
}
