using System.Numerics;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Tests.Pathfinding;

/// <summary>
/// When the picture of where the last selected enemy can get to is made, and when not: which objects it follows, what an edit does to it, how it waits for a pause and the end of a gesture, and that
/// nothing runs while it is off or after its session ended.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EnemyReachServiceTests
{
    private const uint Lara = 0;

    // A walker of TR4 that steps up one click, a statue-like enemy that does not search the boxes, and an enemy that only TRNG has.
    private const uint Walker = 95;
    private const uint Unknown = 484;

    [TestMethod]
    public void NothingIsMadeWhileTheSwitchIsOff()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level, isOn: false);
        rig.Selection.SelectObject(enemy);
        hall.Floor(new RectangleInt2(3, 1, 3, 8), 1024);
        rig.Document.AnnounceRoomGeometryChange(hall.Room);

        Assert.AreEqual(EnemyReachState.Off, rig.Picture.State);
        Assert.IsFalse(rig.Pauses.IsWaiting);
        Assert.AreEqual(0, rig.Announced.Count);

        // It remembers the enemy that was selected meanwhile, and the level is read as it is now.
        rig.Switch(true);
        Assert.AreEqual(EnemyReachState.Building, rig.Picture.State);
        Assert.AreEqual(16, rig.WaitForPicture().Floor.SectorCount);

        rig.Switch(false);
        Assert.AreSame(EnemyReachPicture.Off, rig.Picture);
    }

    [TestMethod]
    public void ThePictureBelongsToTheLastEnemyThatWasSelected()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();
        MoveableInstance lara = hall.Add(EnemyReachRig.Moveable(Lara, 6, 6));
        MoveableInstance other = hall.Add(EnemyReachRig.Moveable(Walker, 7, 7));

        rig.Open(level);
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        rig.Selection.SelectObject(lara);
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        EnemyReachPicture picture = rig.Show(enemy);
        Assert.AreEqual((EnemyReachState.Shown, 64), (picture.State, picture.Floor.SectorCount));
        Assert.AreSame(enemy, picture.Enemy);

        rig.Selection.SelectObject(lara);
        rig.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(2, 2) });
        rig.Selection.SelectObjects([enemy, other]);
        rig.Selection.SelectObject(null);
        Assert.AreSame(picture, rig.Picture);

        // Another enemy is found over the same boxes at once.
        rig.Selection.SelectObject(other);
        Assert.AreSame(other, rig.Picture.Enemy);
        Assert.AreEqual(EnemyReachState.Shown, rig.Picture.State);
        Assert.AreSame(picture.Preview, rig.Picture.Preview);
    }

    [TestMethod]
    public void AnEnemyThatTheBoxesDoNotTellAboutSaysSo()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, _) = CreateHall();
        uint straightAtLara = level.Settings.Engine.Enemies.Movements.First(static entry => entry.Value.Limits is null).Key;

        rig.Open(level);
        rig.Selection.SelectObject(hall.Add(EnemyReachRig.Moveable(Unknown, 2, 2)));
        Assert.AreEqual(EnemyReachState.NotKnown, rig.Picture.State);

        rig.Selection.SelectObject(hall.Add(EnemyReachRig.Moveable(straightAtLara, 2, 2)));
        Assert.AreEqual(EnemyReachState.DoesNotUseBoxes, rig.Picture.State);

        // A slot that the catalog does not name.
        rig.Selection.SelectObject(hall.Add(EnemyReachRig.Moveable(9999, 2, 2)));
        Assert.AreEqual(EnemyReachState.NotKnown, rig.Picture.State);
        Assert.AreEqual(0, rig.Picture.Floor.SectorCount);
    }

    // A damaged level file can hold any number for its game version.
    [TestMethod]
    public void ALevelOfNoKnownGameVersionLetsItsObjectsBeSelected()
    {
        using var rig = new EnemyReachRig();
        (Level level, _, MoveableInstance enemy) = CreateHall();

        level.Settings.GameVersion = (TRVersion.Game)(-1);
        rig.Open(level);
        rig.Selection.SelectObject(enemy);
        Assert.AreEqual(EnemyReachState.NotKnown, rig.Picture.State);
        Assert.IsFalse(TrCatalog.HasMoveable((TRVersion.Game)(-1), enemy.WadObjectId.TypeId));
        Assert.IsTrue(TrCatalog.HasMoveable(TRVersion.Game.TR4, enemy.WadObjectId.TypeId));
    }

    [TestMethod]
    public void AfterAnEditTheOldPictureStaysUntilThePauseIsOver()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        EnemyReachPicture before = rig.Show(enemy);
        rig.Announced.Clear();

        hall.Floor(new RectangleInt2(3, 1, 3, 8), 1024);
        rig.Document.AnnounceRoomGeometryChange(hall.Room);
        rig.Document.AnnounceRoomGeometryChange(hall.Room);

        Assert.IsTrue(rig.Picture.IsOutdated);
        Assert.AreSame(before.Floor, rig.Picture.Floor);
        Assert.IsTrue(rig.Pauses.IsWaiting);

        EnemyReachPicture after = rig.EndPause();
        Assert.AreEqual((EnemyReachState.Shown, 16), (after.State, after.Floor.SectorCount));

        // One picture that is outdated and one that is new.
        CollectionAssert.AreEqual(new[] { EnemyReachState.Shown, EnemyReachState.Shown }, rig.Announced);
    }

    [TestMethod]
    public void NothingIsBuiltWhileSomethingIsDragged()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();
        bool isDragging = true;

        rig.Open(level);
        rig.Show(enemy);
        using IDisposable watch = rig.Viewport.WatchGestures(() => isDragging);

        rig.Document.AnnounceRoomGeometryChange(hall.Room);
        rig.Pauses.End();
        rig.PumpIdle();
        Assert.IsTrue(rig.Picture.IsOutdated);
        Assert.IsTrue(rig.Pauses.IsWaiting);

        isDragging = false;
        Assert.AreEqual(64, rig.EndPause().Floor.SectorCount);
        Assert.IsFalse(rig.Pauses.IsWaiting);
    }

    [TestMethod]
    public void AnEditDuringABuildStartsAnotherOne()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        rig.Selection.SelectObject(enemy);
        Assert.AreEqual(EnemyReachState.Building, rig.Picture.State);

        hall.Floor(new RectangleInt2(3, 1, 3, 8), 1024);
        rig.Document.AnnounceRoomGeometryChange(hall.Room);
        rig.PumpIdle();
        Assert.AreEqual(EnemyReachState.Building, rig.Picture.State);

        Assert.AreEqual(16, rig.EndPause().Floor.SectorCount);
    }

    [TestMethod]
    public void AMovedEnemyIsOnlySearchedForAgain()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        hall.Floor(new RectangleInt2(3, 1, 3, 8), 1024);
        rig.Open(level);
        EnemyReachPicture before = rig.Show(enemy);
        Assert.AreEqual(16, before.Floor.SectorCount);

        enemy.Position = new Vector3(6.5f * Level.SectorSizeUnit, 0.0f, 6.5f * Level.SectorSizeUnit);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Change);
        Assert.IsTrue(rig.Picture.IsOutdated);

        rig.Pauses.End();
        Assert.AreEqual(40, rig.Picture.Floor.SectorCount);
        Assert.AreSame(before.Preview, rig.Picture.Preview);
    }

    [TestMethod]
    public void AnotherSlotChangesWhatIsKnown()
    {
        using var rig = new EnemyReachRig();
        (Level level, _, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        rig.Show(enemy);
        enemy.WadObjectId = new WadMoveableId(Unknown);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Change);
        rig.Pauses.End();
        Assert.AreEqual(EnemyReachState.NotKnown, rig.Picture.State);

        enemy.WadObjectId = new WadMoveableId(Lara);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Change);
        rig.Pauses.End();
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);
        Assert.IsNull(rig.Picture.Enemy);
    }

    [TestMethod]
    public void ADeletedEnemyEndsThePictureAndComesBackWithItsUndo()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        rig.Show(enemy);
        hall.Room.RemoveObject(level, enemy);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Remove, hall.Room);
        rig.Pauses.End();
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        hall.Room.AddObject(level, enemy);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Add);
        Assert.AreEqual(64, rig.EndPause().Floor.SectorCount);

        // Its room is gone, though the enemy still names it.
        level.Rooms[Array.IndexOf(level.Rooms, hall.Room)] = null;
        rig.Document.AnnounceRoomListChange();
        rig.Pauses.End();
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);
    }

    [TestMethod]
    public void TheFlipRoomShowsTheFlippedLevel()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Base", 10, 10);
        MoveableInstance flipping = room.Add(EnemyReachRig.Moveable(Walker, 1, 1));
        RoomBuilder flip = builder.AddFlipRoom(room.Room, 1);

        flip.Floor(new RectangleInt2(3, 1, 3, 8), 1024);
        rig.Open(builder.Build());
        rig.Selection.SelectRooms([room.Room]);

        EnemyReachPicture picture = rig.Show(flipping);
        Assert.AreEqual((false, 64), (picture.IsFlipped, picture.Floor.SectorCount));
        Assert.AreSame(room.Room, picture.Floor.Rooms.Single().Room);

        rig.Selection.SelectRooms([flip.Room]);
        Assert.AreEqual((true, 16), (rig.Picture.IsFlipped, rig.Picture.Floor.SectorCount));
        Assert.AreSame(flip.Room, rig.Picture.Floor.Rooms.Single().Room);
    }

    [TestMethod]
    public void AnotherLevelStartsWithoutAnEnemyAndTheOldOneSaysNothingMore()
    {
        using var rig = new EnemyReachRig();
        (Level first, _, MoveableInstance enemy) = CreateHall();
        (Level second, _, _) = CreateHall();

        rig.Open(first);
        rig.Selection.SelectObject(enemy);
        rig.Host.Open(second);
        rig.Announced.Clear();
        rig.PumpIdle();

        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);
        Assert.AreEqual(0, rig.Announced.Count);
    }

    [TestMethod]
    public void AnotherGameVersionReadsItsOwnTable()
    {
        using var rig = new EnemyReachRig();
        (Level level, _, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        rig.Show(enemy);
        level.Settings.GameVersion = TRVersion.Game.TR1;
        rig.Document.Announce(new GameVersionChangedMessage());
        rig.Pauses.End();

        // No enemy of TR1 has this slot.
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);
    }

    [TestMethod]
    public void AnEnemyInAWallIsInNoBox()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, _) = CreateHall();

        hall.Walls(new RectangleInt2(5, 5, 5, 5));
        rig.Open(level);
        EnemyReachPicture picture = rig.Show(hall.Add(EnemyReachRig.Moveable(Walker, 5, 5)));

        Assert.AreEqual((EnemyReachState.StartsInNoBox, 0), (picture.State, picture.Floor.SectorCount));
    }

    [TestMethod]
    public void AFailureIsSaidAndTheNextChangeTriesAgain()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();
        Sector sector = hall.Room.Sectors[4, 4];

        rig.Open(level);
        hall.Room.Sectors[4, 4] = null!;
        Assert.AreEqual(EnemyReachState.Failed, rig.Show(enemy).State);

        hall.Room.Sectors[4, 4] = sector;
        rig.Document.AnnounceRoomGeometryChange(hall.Room);
        Assert.AreEqual(EnemyReachState.Shown, rig.EndPause().State);
    }

    [TestMethod]
    public void ThePictureTellsWhichSectorsTheEnemyGetsTo()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        hall.Walls(new RectangleInt2(3, 1, 3, 8)).Floor(new RectangleInt2(7, 1, 7, 8), 1024);
        hall.Room.Sectors[3, 2].Type = SectorType.Floor;
        hall.Room.Sectors[3, 2].Flags |= SectorFlags.Box;
        rig.Open(level);
        EnemyReachPicture picture = rig.Show(enemy);

        // Before the wall, in it, the gap with the Box flag, behind it, on the high step, and the border.
        Assert.AreEqual(new EnemyReachCount(2, 0, 2, 0), picture.Count(hall.Room, [new(1, 5), new(2, 5)]));
        Assert.AreEqual(new EnemyReachCount(1, 1, 0, 0), picture.Count(hall.Room, [new(3, 5)]));
        Assert.AreEqual(new EnemyReachCount(1, 0, 1, 1), picture.Count(hall.Room, [new(3, 2)]));
        Assert.AreEqual(new EnemyReachCount(1, 0, 1, 1), picture.Count(hall.Room, [new(5, 5)]));
        Assert.AreEqual(new EnemyReachCount(1, 0, 0, 0), picture.Count(hall.Room, [new(7, 5)]));
        Assert.AreEqual(new EnemyReachCount(1, 1, 0, 0), picture.Count(hall.Room, [new(0, 0)]));
        Assert.AreEqual(default, EnemyReachPicture.Off.Count(hall.Room, [new(1, 5)]));
    }

    // A hall with 8 by 8 sectors of floor and an enemy in a corner.
    private static (Level Level, RoomBuilder Hall, MoveableInstance Enemy) CreateHall()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10);
        MoveableInstance enemy = hall.Add(EnemyReachRig.Moveable(Walker, 1, 1));

        return (builder.Build(), hall, enemy);
    }
}
