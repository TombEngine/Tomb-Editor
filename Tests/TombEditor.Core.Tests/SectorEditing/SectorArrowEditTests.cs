using System.Numerics;
using TombEditor.SectorEditing;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Tests.SectorEditing;

/// <summary>
/// The corners that an edit by a selection arrow moves. The 3D view draws the arrows on split sectors from <see cref="SectorArrowEdit.MovedCorners"/>, so the edit itself must move
/// exactly those corners, or the drawing would show something other than what the keys do.
/// </summary>
[TestClass]
public sealed class SectorArrowEditTests
{
    private const int X = 1;
    private const int Z = 1;

    [TestMethod]
    public void TheEditMovesTheCornersThatTheArrowsAreDrawnFrom()
    {
        foreach (ArrowType arrow in Enum.GetValues<ArrowType>())
        {
            foreach (DiagonalSplit split in Enum.GetValues<DiagonalSplit>())
            {
                foreach (bool isWall in new[] { false, true })
                {
                    foreach (SectorVerticalPart vertical in new[] { SectorVerticalPart.QA, SectorVerticalPart.WS })
                    {
                        foreach (int increment in new[] { 256, -256 })
                        {
                            string label = $"{arrow} on {(isWall ? "a wall" : "a floor")} split {split}, {vertical} by {increment}";
                            Room room = CreateRoom(split, isWall);
                            Sector sector = room.Sectors[X, Z];
                            int[] before = Heights(sector, vertical);

                            bool applied = SectorArrowEdit.Apply(room, X, Z, arrow, vertical, increment, oppositeDiagonalCorner: false, autoSwitchDiagonals: false);

                            SectorCorners moved = SectorCorners.None;

                            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                            {
                                int change = sector.GetHeight(vertical, corner) - before[(int)corner];

                                if (change == 0)
                                    continue;

                                Assert.AreEqual(increment, change, $"{label}: the corner {corner}.");
                                moved |= corner.ToCorners();
                            }

                            Assert.AreEqual(SectorArrowEdit.MovedCorners(arrow, split, isWall), moved, label);
                            Assert.AreEqual(applied, moved != SectorCorners.None, label);
                        }
                    }
                }
            }
        }
    }

    [TestMethod]
    public void ACornerArrowDoesNotMoveTheCornerOfAStepOutwardPastTheOtherEndOfItsSide()
    {
        Room room = CreateRoom(DiagonalSplit.XnZp, isWall: false);
        Sector sector = room.Sectors[X, Z];
        sector.Floor.XpZp = sector.Floor.XnZp;
        int[] before = Heights(sector, SectorVerticalPart.QA);

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNW, SectorVerticalPart.QA, -256, false, false));
        CollectionAssert.AreEqual(before, Heights(sector, SectorVerticalPart.QA));

        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNW, SectorVerticalPart.QA, 256, false, false));
        Assert.AreEqual(before[(int)SectorEdge.XnZp] + 256, sector.Floor.XnZp);
    }

    [TestMethod]
    public void TheDragToolTurnsAStepRoundToRaiseTheCornerItHolds()
    {
        Room room = CreateRoom(DiagonalSplit.XpZn, isWall: false);
        Sector sector = room.Sectors[X, Z];
        sector.Floor.XpZp = sector.Floor.XnZp;

        Assert.IsFalse(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNW, SectorVerticalPart.QA, 256, false, autoSwitchDiagonals: false));
        Assert.AreEqual(DiagonalSplit.XpZn, sector.Floor.DiagonalSplit);

        int[] before = Heights(sector, SectorVerticalPart.QA);
        Assert.IsTrue(SectorArrowEdit.Apply(room, X, Z, ArrowType.CornerNW, SectorVerticalPart.QA, 256, false, autoSwitchDiagonals: true));

        // The half turn swaps the opposite corners, then the corner of the arrow rises.
        Assert.AreEqual(DiagonalSplit.XnZp, sector.Floor.DiagonalSplit);
        Assert.AreEqual(before[(int)SectorEdge.XpZn] + 256, sector.Floor.XnZp);
        Assert.AreEqual(before[(int)SectorEdge.XnZp], sector.Floor.XpZn);
    }

    // A sector with a different height at every corner, so that no rule that looks at the heights stops an edit.
    private static Room CreateRoom(DiagonalSplit split, bool isWall)
    {
        var room = new Room(Level.CreateSimpleLevel(), 4, 4, Vector3.One);
        Sector sector = room.Sectors[X, Z];
        sector.Type = isWall ? SectorType.Wall : SectorType.Floor;
        sector.Floor.DiagonalSplit = split;
        sector.Ceiling.DiagonalSplit = split;

        for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
        {
            sector.Floor.SetHeight(corner, 128 * (int)corner);
            sector.Ceiling.SetHeight(corner, 3072 - 128 * (int)corner);
        }

        return room;
    }

    private static int[] Heights(Sector sector, SectorVerticalPart vertical)
        => [.. Enumerable.Range(0, (int)SectorEdge.Count).Select(corner => sector.GetHeight(vertical, (SectorEdge)corner))];
}
