using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Splitting an area out of the middle of a room: the area moves to a new room, and the old room is solid there.
/// </summary>
[TestClass]
public class RoomSplitTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    public void AStepInTheMovedAreaBecomesAFullWall_AndItsGhostBlockMovesNothingThere()
    {
        var offsets = new SectorSurface { XnZp = Click, XpZp = Click, XpZn = Click, XnZn = Click };
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        Room room = builder.AddRoom("Hall", 8, 8)
            .FloorCorners(3, 3, 2 * Click, 2 * Click, 0, 2 * Click, DiagonalSplit.XnZp)
            .DiagonalWall(4, 4, DiagonalSplit.XpZp).Room;
        Level level = builder.Build();

        foreach (VectorInt2 position in new VectorInt2[] { new(3, 3), new(4, 4) })
            room.AddObject(level, new GhostBlockInstance { SectorPosition = position, Floor = offsets, Ceiling = offsets });

        Room moved = RoomSplit.Split(room, level, new RectangleInt2(2, 2, 5, 5));

        foreach (Sector solid in new[] { room.Sectors[3, 3], room.Sectors[4, 4] })
        {
            Assert.IsTrue(solid.IsFullWall);
            Assert.AreEqual(DiagonalSplit.None, solid.Ceiling.DiagonalSplit);
            Assert.IsFalse(solid.GhostBlock.Valid);
            Assert.AreEqual(offsets, solid.GhostBlock.Floor, "The offsets are kept for when the wall is removed.");
        }

        Assert.AreEqual(DiagonalSplit.XnZp, moved.Sectors[1, 1].Floor.DiagonalSplit);
        Assert.IsTrue(moved.Sectors[2, 2].IsDiagonalWall);
        Assert.IsTrue(moved.Sectors[1, 1].GhostBlock.Valid);
        Assert.IsTrue(moved.Sectors[2, 2].GhostBlock.Valid);
    }
}
