using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A floor portal of the collision in a sector with a ghost block: it is open where the moved floor still lies in the plane of the portal. On a diagonal step or wall the
/// half in the plane of the portal is the drawn portal, and only offsets of that half can close it.
/// </summary>
[TestClass]
public class GhostBlockPortalTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly DiagonalSplit[] s_splits = [DiagonalSplit.XnZp, DiagonalSplit.XpZp, DiagonalSplit.XpZn, DiagonalSplit.XnZn];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AGhostBlockWithoutOffsetsLeavesAPortalAsItIsDrawn(bool wall)
    {
        foreach (DiagonalSplit split in s_splits)
        {
            (Room.RoomConnectionType drawn, Room.RoomConnectionType collision) = Connect(split, wall, default);

            Assert.AreNotEqual(Room.RoomConnectionType.NoPortal, drawn, split.ToString());
            Assert.AreEqual(drawn, collision, split.ToString());
        }
    }

    [TestMethod]
    public void OnlyTheOffsetsOfTheOpenHalfOfAStepCloseItsPortal()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            foreach (SectorEdge corner in new[] { SectorEdge.XnZp, SectorEdge.XpZp, SectorEdge.XpZn, SectorEdge.XnZn })
            {
                var offsets = new SectorSurface();
                offsets.SetHeight(corner, Click);
                (Room.RoomConnectionType drawn, Room.RoomConnectionType collision) = Connect(split, wall: false, offsets);

                Assert.AreEqual(corner == split.GetMainCorner() ? drawn : Room.RoomConnectionType.NoPortal, collision, $"{split}, {corner}");
            }
        }
    }

    [TestMethod]
    public void AGhostBlockThatLevelsAStepOpensTheWholePortal()
    {
        foreach (DiagonalSplit split in s_splits)
        {
            SectorSurface offsets = Step(split);
            offsets.XnZp *= -1;
            offsets.XpZp *= -1;
            offsets.XpZn *= -1;
            offsets.XnZn *= -1;

            Assert.AreEqual(Room.RoomConnectionType.FullPortal, Connect(split, wall: false, offsets).Collision, split.ToString());
        }
    }

    // A step or a diagonal wall whose main half is two clicks above the plane of a floor portal and whose step half lies in it, with a ghost block.
    private static (Room.RoomConnectionType Drawn, Room.RoomConnectionType Collision) Connect(DiagonalSplit split, bool wall, SectorSurface offsets)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder upper = builder.AddRoom("Upper", 3, 3);
        RoomBuilder lower = builder.AddRoom("Lower", 3, 3, new VectorInt3(0, -12 * Click, 0));
        SectorSurface step = Step(split);

        upper.FloorCorners(1, 1, step.XnZp, step.XpZp, step.XpZn, step.XnZn, split);

        if (wall)
            upper.DiagonalWall(1, 1, split);

        upper.GhostBlock(1, 1, offsets, default);
        upper.Portal(new RectangleInt2(1, 1, 1, 1), PortalDirection.Floor, lower.Room);
        builder.Build();

        var position = new VectorInt2(1, 1);
        return (upper.Room.GetFloorRoomConnectionInfo(position).AnyType, upper.Room.GetFloorRoomConnectionInfo(position, includeGhostBlock: true).AnyType);
    }

    private static SectorSurface Step(DiagonalSplit split)
    {
        var step = new SectorSurface { XnZp = 2 * Click, XpZp = 2 * Click, XpZn = 2 * Click, XnZn = 2 * Click };
        step.SetHeight(split.GetApex(), 0);
        return step;
    }
}
