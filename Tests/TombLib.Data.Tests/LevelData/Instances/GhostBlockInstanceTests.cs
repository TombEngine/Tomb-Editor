using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>
/// Which offsets of a ghost block have an effect: all four on a sector without a wall, those of the open half on a diagonal wall, and none on a full wall. The offsets without effect are
/// kept, so they act again when the wall is changed.
/// </summary>
[TestClass]
public class GhostBlockInstanceTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];
    private static readonly SectorEdge[] s_corners = [SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn];

    [TestMethod]
    public void OnADiagonalWallTheOffsetOfTheSolidHalfHasNoEffect()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in s_corners)
            {
                var offsets = new SectorSurface();
                offsets.SetHeight(corner, Click);
                GhostBlockInstance ghostBlock = Place(room => room.DiagonalWall(1, 1, split), offsets);
                bool isHidden = corner == split.GetMainCorner();
                string message = split + " " + corner;

                Assert.AreEqual(isHidden, ghostBlock.IsHiddenCorner(corner), message);
                Assert.AreEqual(!isHidden, ghostBlock.ValidFloor, message);
                Assert.AreEqual(!isHidden, ghostBlock.Valid, message);
                Assert.AreEqual(isHidden ? 0 : Click, ghostBlock.GetActingOffsets(floor: true).GetHeight(corner), message);
                Assert.AreEqual(Click, ghostBlock.Floor.GetHeight(corner), "The offset is kept: " + message);
                Assert.IsTrue(ghostBlock.HasOffsets);
                Assert.IsFalse(ghostBlock.ValidCeiling);
            }
        }
    }

    [TestMethod]
    public void OnAFullWallNoOffsetHasAnEffectUntilTheWallIsGone()
    {
        var offsets = new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click };
        GhostBlockInstance ghostBlock = Place(room => room.Walls(new RectangleInt2(1, 1, 1, 1)), offsets);

        Assert.IsFalse(ghostBlock.Editable);
        Assert.IsFalse(ghostBlock.Valid);
        Assert.AreEqual(ghostBlock.Sector.Floor, ghostBlock.Sector.GetCollisionSurface(floor: true));

        ghostBlock.Sector.Type = SectorType.Floor;

        Assert.IsTrue(ghostBlock.Editable);
        Assert.IsTrue(ghostBlock.Valid);
        Assert.AreEqual(ghostBlock.Sector.Floor.XnZp + Click, ghostBlock.Sector.GetCollisionSurface(floor: true).XnZp);
        Assert.IsFalse(s_corners.Any(ghostBlock.IsHiddenCorner));
    }

    private static GhostBlockInstance Place(Action<RoomBuilder> shape, SectorSurface floor)
    {
        RoomBuilder room = new LevelBuilder(TRVersion.Game.TombEngine).AddRoom("Room", 3, 3);
        shape(room);

        return room.GhostBlock(1, 1, floor, default);
    }
}
