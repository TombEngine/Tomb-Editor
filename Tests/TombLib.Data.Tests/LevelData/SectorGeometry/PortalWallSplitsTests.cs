using TestSupport;
using TombLib.Data.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.SectorGeometry;

/// <summary>
/// A wall that had extra splits before a portal opened it. The splits divide what is left of the wall below and above the opening, and nothing of them stands
/// in the opening.
/// </summary>
[TestClass]
public class PortalWallSplitsTests
{
    private const int Click = 256;
    private const int RoomHeight = 12;
    private const int Along = 3;
    private const int Size = 8;

    private static readonly (Direction Side, PortalDirection Portal, VectorInt2 Wall, VectorInt2 Behind, VectorInt3 Offset)[] s_walls =
    [
        (Direction.NegativeX, PortalDirection.WallPositiveX, new VectorInt2(Size - 1, Along), new VectorInt2(1, Along), new VectorInt3(Size - 2, 0, 0)),
        (Direction.PositiveX, PortalDirection.WallNegativeX, new VectorInt2(0, Along), new VectorInt2(Size - 2, Along), new VectorInt3(2 - Size, 0, 0)),
        (Direction.NegativeZ, PortalDirection.WallPositiveZ, new VectorInt2(Along, Size - 1), new VectorInt2(Along, 1), new VectorInt3(0, 0, Size - 2)),
        (Direction.PositiveZ, PortalDirection.WallNegativeZ, new VectorInt2(Along, 0), new VectorInt2(Along, Size - 2), new VectorInt3(0, 0, 2 - Size))
    ];

    [TestMethod]
    [DataRow(0)]
    [DataRow(-3)]
    [DataRow(2)]
    public void TheWallAroundAnOpeningIsDrawnOnceAndNothingStandsInTheOpening(int lift)
    {
        var faults = new List<string>();
        int openings = 0;

        foreach (var (side, direction, wall, behind, offset) in s_walls)
        {
            (Level level, Room room, Room other) = CreateRooms(offset, lift);
            room.AddObject(level, new PortalInstance(new RectangleInt2(wall, wall), direction, other));

            foreach (int[] floors in new int[][] { [], [3], [6, 2], [5, 4] })
            {
                foreach (int[] ceilings in new int[][] { [], [9], [7, 10] })
                {
                    SetSplits(room.Sectors[wall.X, wall.Y], floors, ceilings);

                    for (int bottom = 0; bottom < RoomHeight; bottom++)
                    {
                        for (int top = bottom + 1; top <= RoomHeight; top++)
                        {
                            // The second round tilts the floor of the opening.
                            for (int tilt = 0; tilt < 2; tilt++)
                            {
                                Sector beyond = other.Sectors[behind.X, behind.Y];
                                beyond.Floor.SetHeight((bottom - lift) * Click);
                                beyond.Ceiling.SetHeight((top - lift) * Click);

                                if (tilt == 1)
                                {
                                    beyond.Floor.XnZn += Click;
                                    beyond.Floor.XpZp += Click;
                                }

                                room.BuildGeometry();
                                openings++;

                                if (RoomWalls.FindFaultOfSide(room, wall, side) is { } fault)
                                    faults.Add($"splits {string.Join(" ", floors)} / {string.Join(" ", ceilings)}, opening {bottom} to {top}: {fault}");
                            }
                        }
                    }
                }
            }
        }

        Assert.AreEqual(4 * 4 * 3 * 78 * 2, openings);
        Assert.AreEqual(0, faults.Count, string.Join(Environment.NewLine, faults.Take(8)));
    }

    [TestMethod]
    public void TheSplitsDivideTheWallBelowAndAboveTheOpening()
    {
        foreach (var (side, direction, wall, behind, offset) in s_walls)
        {
            (Level level, Room room, Room other) = CreateRooms(offset, 0);
            SetSplits(room.Sectors[wall.X, wall.Y], [6, 2], [10]);

            // The split at 6 clicks lies in the opening; those at 2 and 10 clicks do not.
            Sector beyond = other.Sectors[behind.X, behind.Y];
            beyond.Floor.SetHeight(5 * Click);
            beyond.Ceiling.SetHeight(8 * Click);
            room.AddObject(level, new PortalInstance(new RectangleInt2(wall, wall), direction, other));
            room.BuildGeometry();

            Assert.AreEqual("0-2, 2-5, 8-10, 10-12", Pieces(room, wall, side), $"{side}, with the portal");

            room.RemoveObject(level, room.Portals.Single());
            room.BuildGeometry();

            Assert.AreEqual("0-2, 2-6, 6-8, 8-10, 10-12", Pieces(room, wall, side), $"{side}, without the portal again");
        }
    }

    /// <summary>The faces of a wall from the bottom up, in clicks.</summary>
    private static string Pieces(Room room, VectorInt2 wall, Direction side)
        => string.Join(", ", RoomWalls.FacesOf(room, wall, side)
            .Select(static face => (Bottom: face.Points.Min(static corner => (int)corner.Y) / Click, Top: face.Points.Max(static corner => (int)corner.Y) / Click))
            .Order()
            .Select(static face => $"{face.Bottom}-{face.Top}"));

    private static (Level Level, Room Room, Room Other) CreateRooms(VectorInt3 offset, int lift)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);

        builder.AddRoom("Room", Size, Size, new VectorInt3(20, 0, 20), slot: 0, ceiling: RoomHeight * Click);
        builder.AddRoom("Behind", Size, Size, new VectorInt3(20, lift * Click, 20) + offset, slot: 1, ceiling: RoomHeight * Click);

        Level level = builder.Build();

        return (level, level.Rooms[0], level.Rooms[1]);
    }

    private static void SetSplits(Sector sector, int[] floors, int[] ceilings)
    {
        sector.Floor.SetHeight(8 * Click);
        sector.Ceiling.SetHeight(8 * Click);
        sector.ExtraFloorSplits.Clear();
        sector.ExtraCeilingSplits.Clear();
        sector.ExtraFloorSplits.AddRange(floors.Select(static height => new SectorSplit(height * Click)));
        sector.ExtraCeilingSplits.AddRange(ceilings.Select(static height => new SectorSplit(height * Click)));
    }
}
