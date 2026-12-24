using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A floor portal of the collision in a sector whose ghost block has a diagonal of its own: each half of it opens the portal under it when it lies in the plane of the portal, and a wall half never
/// does.
/// </summary>
[TestClass]
public class GhostBlockDiagonalPortalTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly Room s_room = new(new Level(), 3, 3, Vector3.Zero);
    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EachHalfInThePlaneOfThePortalOpensIt(bool ceiling)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (bool wall in new[] { false, true })
            {
                foreach (int main in new[] { 0, 1 })
                {
                    foreach (int step in new[] { 0, 1 })
                    {
                        Sector sector = CreateSector();
                        Sector other = CreateSector();
                        GhostBlockInstance ghostBlock = AddGhostBlock(sector);
                        SectorSurface offsets = Halves(split, main, step);
                        SectorSurface otherOffsets = wall ? Halves(split, 0, 0) : default;
                        ghostBlock.SetShape(ceiling ? otherOffsets : offsets, ceiling ? offsets : otherOffsets, wall);

                        bool isMainOpen = main == 0 && !wall;
                        bool isStepOpen = step == 0;
                        Room.RoomConnectionType expected = (isMainOpen, isStepOpen) switch
                        {
                            (true, true) => Room.RoomConnectionType.FullPortal,
                            (true, false) => Triangle(split.GetMainCorner()),
                            (false, true) => Triangle(split.GetApex()),
                            _ => Room.RoomConnectionType.NoPortal
                        };

                        Assert.AreEqual(expected, ceiling ? Connect(sector, other) : Connect(other, sector), $"{split}, wall {wall}, main {main}, step {step}");
                        Assert.AreEqual(Room.RoomConnectionType.FullPortal, Draw(ceiling ? sector : other, ceiling ? other : sector), "The drawn portal stays.");
                    }
                }
            }
        }
    }

    [TestMethod]
    public void ADiagonalAcrossADrawnStepClosesWhatItDoesNotBringToThePortal()
    {
        // The drawn step half at the corner XpZn is the portal; the line of the ghost block crosses it.
        Sector above = CreateSector();
        above.Floor = Halves(DiagonalSplit.XnZp, 2, 0);
        Sector below = CreateSector();
        GhostBlockInstance ghostBlock = AddGhostBlock(above);

        Assert.AreEqual(Room.RoomConnectionType.TriangularPortalXpZn, Connect(below, above));

        ghostBlock.SetShape(Halves(DiagonalSplit.XpZp, 0, 0), default, wallHalf: false);
        Assert.AreEqual(Room.RoomConnectionType.NoPortal, Connect(below, above));

        // The half at XnZn is brought down to the portal: from the two raised corners and from the low one.
        ghostBlock.SetShape(new SectorSurface { XnZn = -2 * Click, XnZp = -2 * Click, DiagonalSplit = DiagonalSplit.XnZn }, default, wallHalf: false);
        Assert.AreEqual(Room.RoomConnectionType.TriangularPortalXnZn, Connect(below, above));
    }

    [TestMethod]
    public void TwoGhostBlocksWithTheSameDiagonalMeetHalfByHalf_AndWallsInDifferentHalvesNever()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            Sector above = CreateSector();
            Sector below = CreateSector();
            GhostBlockInstance ghostAbove = AddGhostBlock(above);
            GhostBlockInstance ghostBelow = AddGhostBlock(below);

            ghostAbove.SetShape(Halves(split, 2, 0), default, wallHalf: false);
            ghostBelow.SetShape(default, Halves(split, 2, -1), wallHalf: false);
            Assert.AreEqual(Triangle(split.GetMainCorner()), Connect(below, above), split.ToString());

            ghostAbove.SetShape(Halves(split, 0, 0), Halves(split, 0, 0), wallHalf: true);
            ghostBelow.SetShape(Halves(split, 0, 0), Halves(split, 0, 0), wallHalf: true);
            Assert.AreEqual(Triangle(split.GetApex()), Connect(below, above), split.ToString());

            ghostBelow.SetShape(Halves(split.GetOpposite(), 0, 0), Halves(split.GetOpposite(), 0, 0), wallHalf: true);
            Assert.AreEqual(Room.RoomConnectionType.NoPortal, Connect(below, above), split.ToString());
        }
    }

    private static Room.RoomConnectionType Triangle(SectorEdge own) => own switch
    {
        SectorEdge.XnZp => Room.RoomConnectionType.TriangularPortalXnZp,
        SectorEdge.XpZp => Room.RoomConnectionType.TriangularPortalXpZp,
        SectorEdge.XpZn => Room.RoomConnectionType.TriangularPortalXpZn,
        _ => Room.RoomConnectionType.TriangularPortalXnZn
    };

    private static Room.RoomConnectionType Connect(Sector below, Sector above)
        => Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, below, above, includeGhostBlock: true);

    private static Room.RoomConnectionType Draw(Sector below, Sector above)
        => Room.CalculateRoomConnectionTypeWithoutAlternates(s_room, s_room, below, above, includeGhostBlock: false);

    private static SectorSurface Halves(DiagonalSplit split, int main, int step)
    {
        var surface = new SectorSurface { DiagonalSplit = split };
        surface.SetHeight(main * Click);
        surface.SetHeight(split.GetApex(), step * Click);

        return surface;
    }

    // A sector whose floor and ceiling lie in the plane of the portal.
    private static Sector CreateSector()
    {
        Sector sector = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Room", 3, 3).Room.Sectors[1, 1];
        sector.Floor = default;
        sector.Ceiling = default;

        return sector;
    }

    private static GhostBlockInstance AddGhostBlock(Sector sector)
    {
        Level level = new LevelBuilder(TRVersion.Game.TombEngine).Level;
        Room room = new(level, 3, 3, Vector3.Zero);
        room.Sectors[1, 1] = sector;
        var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(1, 1) };
        room.AddObject(level, ghostBlock);

        return ghostBlock;
    }
}
