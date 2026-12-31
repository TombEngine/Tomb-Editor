using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The copy of a level that the pathfinding is built from on another thread. That it gives the data of the level itself, <see cref="PathfindingPreviewTests"/> checks for every level of the records and
/// <see cref="PathfindingInputStampTests"/> for each input.
/// </summary>
[TestClass]
public class PathfindingSnapshotTests
{
    [TestMethod]
    public void AChangeOfTheLevelAfterwardsDoesNotReachTheCopy()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8);
        RoomBuilder side = builder.AddRoom("Side", 6, 8, new VectorInt3(6, 0, 0));
        PortalInstance portal = hall.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, side.Room);
        GhostBlockInstance ghostBlock = hall.GhostBlock(2, 2, new SectorSurface { XnZp = 256, XpZp = 256, XpZn = 256, XnZn = 256 }, default);
        PathfindingPreview before = PathfindingPreview.Build(builder.Level);
        PathfindingSnapshot snapshot = PathfindingSnapshot.Take(builder.Level);

        ghostBlock.Floor = default;
        portal.Opacity = PortalOpacity.SolidFaces;
        hall.Walls(new RectangleInt2(4, 1, 4, 6));
        side.Room.Properties.Type = RoomType.Water;
        side.Room.Position += new VectorInt3(20, 0, 0);
        builder.Level.Rooms[1] = null;

        Assert.AreSame(before, snapshot.Build(before));
        Assert.AreNotSame(before, PathfindingSnapshot.Take(builder.Level).Build(before));
    }

    [TestMethod]
    public void ThePreviewNamesTheRoomsOfTheLevel()
    {
        Level level = PathfindingLevels.Build("FlipRooms", TRVersion.Game.TR4);
        PathfindingPreview preview = PathfindingPreview.Build(level);

        CollectionAssert.IsSubsetOf(preview.Data.Rooms.ToArray(), level.ExistingRooms.ToArray());
        CollectionAssert.IsSubsetOf(preview.Data.Boxes.Select(static box => box.Room).Distinct().ToArray(), level.ExistingRooms.ToArray());
        CollectionAssert.AreEqual(level.Rooms, preview.Rooms.ToArray());
    }

    [TestMethod]
    public void TakingACopyLeavesTheLevelAsItIs()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);
        GhostBlockInstance ghostBlock = hall.GhostBlock(2, 2, default, default);

        PathfindingSnapshot.Take(builder.Level).Build();

        Assert.AreSame(hall.Room, ghostBlock.Room);
        Assert.AreSame(ghostBlock, hall.Room.Sectors[2, 2].GhostBlock);
        Assert.AreEqual(1, builder.Level.ExistingRooms.Count);
    }

    [TestMethod]
    public void ARoomThatOnlyAPortalNamesIsCopiedToo()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 6);
        RoomBuilder gone = builder.AddRoom("Gone", 6, 6, new VectorInt3(4, 0, 0));
        hall.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, gone.Room);
        builder.Level.Rooms[1] = null;

        PathfindingPreview preview = PathfindingPreview.Build(builder.Level);

        Assert.AreEqual(1, preview.Data.Rooms.Count());
        Assert.AreNotEqual(PathfindingData.NoBox, preview.BoxAt(hall.Room, 1, 1));
        Assert.AreEqual(PathfindingData.NoBox, preview.BoxAt(gone.Room, 1, 1));
    }

    [TestMethod]
    public void ABuildCanBeEndedEarly()
    {
        PathfindingSnapshot snapshot = PathfindingSnapshot.Take(PathfindingLevels.Build("Flat", TRVersion.Game.TR4));

        Assert.ThrowsException<OperationCanceledException>(() => snapshot.Build(cancellationToken: new CancellationToken(canceled: true)));
    }
}
