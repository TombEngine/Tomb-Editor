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
/// When the picture of where the selected enemy can get to is made, and when not: which objects it follows, what an edit does to it, how it waits for a pause and the end of a gesture, and that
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

    // One that climbs, and a flat bridge.
    private const uint Baddy = 41;
    private const uint BridgeOfTr4 = 336;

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

        // It takes the enemy that was selected meanwhile, and the level is read as it is now.
        rig.Switch(true);
        Assert.AreEqual(EnemyReachState.Building, rig.Announced[0]);
        Assert.AreEqual(16, rig.WaitForPicture().Floor.SectorCount);

        rig.Switch(false);
        Assert.AreSame(EnemyReachPicture.Off, rig.Picture);
    }

    [TestMethod]
    public void ThePictureBelongsToTheSelectedEnemy()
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

        // Selected sectors leave the object selected.
        rig.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(2, 2), End = new VectorInt2(2, 2) });
        Assert.AreSame(picture, rig.Picture);

        foreach (ObjectInstance[] objects in new ObjectInstance[][] { [], [lara], [enemy, other] })
        {
            rig.Selection.SelectObject(enemy);
            Assert.AreEqual(64, rig.Picture.Floor.SectorCount);

            rig.Selection.SelectObjects(objects);
            Assert.AreEqual((EnemyReachState.NoEnemy, 0), (rig.Picture.State, rig.Picture.Floor.SectorCount), objects.Length.ToString());
            Assert.IsNull(rig.Picture.Enemy);
            Assert.IsFalse(rig.Pauses.IsWaiting);
        }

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

    [TestMethod]
    public void ATextWithoutAFloorStaysAsItIsAfterAnEdit()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, _) = CreateHall();

        hall.Walls(new RectangleInt2(5, 5, 5, 5));
        rig.Open(level);

        foreach ((uint slot, int x, EnemyReachState state) in new[] { (Unknown, 2, EnemyReachState.NotKnown), (Walker, 5, EnemyReachState.StartsInNoBox) })
        {
            rig.Show(hall.Add(EnemyReachRig.Moveable(slot, x, 5)));
            Assert.AreEqual(state, rig.Picture.State);
            rig.Announced.Clear();
            rig.Document.AnnounceRoomGeometryChange(hall.Room);
            Assert.AreEqual((state, false), (rig.Picture.State, rig.Picture.IsOutdated));
            rig.Pauses.End();
            rig.PumpIdle();
            Assert.IsTrue(rig.Announced.All(announced => announced == state), string.Join(", ", rig.Announced));
        }
    }

    // A trigger, the name of a room and its light are announced like the changes that make other boxes.
    [TestMethod]
    public void AChangeThatLeavesTheBoxesAsTheyAreLeavesThePicture()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        EnemyReachPicture before = rig.Show(enemy);

        hall.Room.Name = "Another name";
        rig.Document.Announce(new RoomPropertiesChangedMessage(hall.Room));
        rig.Document.Announce(new RoomSectorPropertiesChangedMessage(hall.Room));
        rig.Pauses.End();
        rig.PumpIdle();
        Assert.AreSame(before, rig.Picture);

        // A sector with the Box flag does not.
        rig.Announced.Clear();
        hall.Flags(new RectangleInt2(4, 4, 4, 4), SectorFlags.Box);
        rig.Document.Announce(new RoomSectorPropertiesChangedMessage(hall.Room));
        rig.Pauses.End();
        rig.PumpIdle();
        Assert.AreEqual(1, rig.Picture.Floor.Rooms.Single().Tiles.Count(static tile => tile.HasBoxFlag));
        Assert.AreEqual(2, rig.Announced.Count, "One picture that is outdated and one that is new.");
    }

    // Another enemy is selected while the boxes are compared.
    [TestMethod]
    public void AnEnemyThatIsSelectedAfterSuchAChangeIsFound()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();
        MoveableInstance other = hall.Add(EnemyReachRig.Moveable(Walker, 7, 7));

        rig.Open(level);
        rig.Show(enemy);
        rig.Document.Announce(new RoomPropertiesChangedMessage(hall.Room));
        rig.Pauses.End();
        Assert.AreSame(other, rig.Show(other).Enemy);
        Assert.AreEqual(EnemyReachState.Shown, rig.Picture.State);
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
    public void ADeletedEnemyEndsThePictureUntilItIsBackAndSelected()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHall();

        rig.Open(level);
        rig.Show(enemy);
        hall.Room.RemoveObject(level, enemy);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Remove, hall.Room);
        Assert.IsFalse(rig.Pauses.IsWaiting);
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        hall.Room.AddObject(level, enemy);
        rig.Document.AnnounceObjectChange(enemy, ObjectChangeType.Add);
        Assert.IsFalse(rig.Pauses.IsWaiting);
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        rig.Selection.SelectObject(enemy);
        Assert.AreEqual(64, rig.Picture.Floor.SectorCount);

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

    // The sector of a doorway belongs to the border of one room, and in the game to the room behind it.
    [TestMethod]
    public void ADoorwayIsTheSectorBehindIt()
    {
        using var rig = new EnemyReachRig();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder first = builder.AddRoom("First", 6, 6);
        RoomBuilder second = builder.AddRoom("Second", 6, 6, new VectorInt3(4, 0, 0));
        PortalInstance portal = first.Portal(new RectangleInt2(5, 2, 5, 3), PortalDirection.WallPositiveX, second.Room);
        MoveableInstance enemy = first.Add(EnemyReachRig.Moveable(Walker, 1, 1));
        MoveableInstance inDoorway = first.Add(EnemyReachRig.Moveable(Walker, 5, 2));

        rig.Open(builder.Build());
        EnemyReachPicture picture = rig.Show(enemy);
        Assert.AreEqual(new EnemyReachCount(1, 0, 1, 0), picture.Count(second.Room, [new(1, 2)]));
        Assert.AreEqual(new EnemyReachCount(1, 0, 1, 0), picture.Count(first.Room, [new(5, 2)]));
        Assert.AreEqual(new EnemyReachCount(4, 2, 2, 0), picture.Count(first.Room, [new(5, 1), new(5, 2), new(5, 3), new(5, 4)]));
        Assert.AreEqual(new EnemyReachCount(1, 1, 0, 0), picture.Count(first.Room, [new(99, 99)]));

        rig.Selection.SelectObject(inDoorway);
        Assert.AreEqual((EnemyReachState.Shown, 32), (rig.Picture.State, rig.Picture.Floor.SectorCount));

        portal.Opacity = PortalOpacity.SolidFaces;
        rig.Document.AnnounceRoomGeometryChange(first.Room);
        Assert.AreEqual(EnemyReachState.StartsInNoBox, rig.EndPause().State);
    }

    // The hall has a box of its own over the water, but the floor that is seen there is the one of the pool.
    [TestMethod]
    public void AnEnemyInTheAirOverAnOpeningStartsOnTheFloorBelow()
    {
        const uint shark = 93;

        using var rig = new EnemyReachRig();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, 20 * Level.FullClickHeight, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, 18 * Level.FullClickHeight, 2), ceiling: 2 * Level.FullClickHeight);
        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);
        MoveableInstance enemy = hall.Add(EnemyReachRig.Moveable(shark, 4, 4));

        rig.Open(builder.Build());
        EnemyReachPicture picture = rig.Show(enemy);

        Assert.AreEqual((EnemyReachState.Shown, 16), (picture.State, picture.Floor.SectorCount));
        Assert.AreSame(pool.Room, picture.Floor.Rooms.Single().Room);
    }

    [TestMethod]
    [DataRow(0.2f, 48)]
    [DataRow(0.8f, 16)]
    public void AnEnemyAtADiagonalShoreStartsOnTheSideWhereItStands(float part, int sectors)
    {
        using var rig = new EnemyReachRig();
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, 20 * Level.FullClickHeight, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, 19 * Level.FullClickHeight, 2), ceiling: Level.FullClickHeight);
        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);
        hall.FloorCorners(3, 3, 0, 0, 0, Level.FullClickHeight, DiagonalSplit.XnZn);
        MoveableInstance enemy = hall.Add(EnemyReachRig.Moveable(Baddy, 3, 3));
        enemy.Position = new Vector3((3 + part) * Level.SectorSizeUnit, Level.FullClickHeight, (3 + part) * Level.SectorSizeUnit);

        rig.Open(builder.Build());
        EnemyReachPicture picture = rig.Show(enemy);

        Assert.AreEqual((EnemyReachState.Shown, sectors), (picture.State, picture.Floor.SectorCount));
        Assert.AreSame((sectors == 48 ? hall : pool).Room, picture.Floor.Rooms.Single().Room);
        Assert.AreEqual(sectors == 48 ? 1 : 0, picture.Count(hall.Room, [new(1, 1)]).Reached);
    }

    // Undo, redo and extensions change a bridge while the enemy stays selected.
    [TestMethod]
    public void ABridgeIsFollowedWhileTheEnemyIsSelected()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHallOverPool();
        MoveableInstance bridge = EnemyReachRig.Moveable(BridgeOfTr4, 4, 4);

        rig.Open(level);
        Assert.AreEqual("Pool 16", Marked(rig.Show(enemy)));

        hall.Room.AddObject(level, bridge);
        Change(bridge, ObjectChangeType.Add, "Hall 48");

        hall.Room.RemoveObject(level, bridge);
        Change(bridge, ObjectChangeType.Remove, "Pool 16");

        hall.Room.AddObject(level, bridge);
        Change(bridge, ObjectChangeType.Add, "Hall 48");

        bridge.Position += new Vector3(0.0f, 0.0f, 3 * Level.SectorSizeUnit);
        Change(bridge, ObjectChangeType.Change, "Pool 16");

        // A bridge that is put back while it is selected itself counts for the enemy that is selected after it.
        rig.Selection.SelectObject(bridge);
        bridge.Position -= new Vector3(0.0f, 0.0f, 3 * Level.SectorSizeUnit);
        rig.Document.AnnounceObjectChange(bridge, ObjectChangeType.Change, hall.Room);
        rig.Pauses.End();
        Assert.AreEqual(EnemyReachState.NoEnemy, rig.Picture.State);

        rig.Selection.SelectObject(enemy);
        Assert.AreEqual("Hall 48", Marked(rig.Picture));

        void Change(ObjectInstance instance, ObjectChangeType change, string expected)
        {
            rig.Document.AnnounceObjectChange(instance, change, hall.Room);
            Assert.IsTrue(rig.Picture.IsOutdated, change.ToString());
            Assert.AreEqual(expected, Marked(rig.EndPause()), change.ToString());
        }
    }

    [TestMethod]
    public void AnotherMoveableThatIsNotSelectedAsksForNoPicture()
    {
        using var rig = new EnemyReachRig();
        (Level level, RoomBuilder hall, MoveableInstance enemy) = CreateHallOverPool();
        MoveableInstance lara = hall.Add(EnemyReachRig.Moveable(Lara, 4, 4));

        rig.Open(level);
        rig.Show(enemy);
        rig.Document.AnnounceObjectChange(lara, ObjectChangeType.Change);

        Assert.IsFalse(rig.Picture.IsOutdated);
        Assert.IsFalse(rig.Pauses.IsWaiting);
    }

    // An enemy that climbs, in the air over a pool of 4 by 4 sectors in a hall of 8 by 8. The scene lies high up, because the classic generator takes any pool at height zero for a shallow one.
    private static (Level Level, RoomBuilder Hall, MoveableInstance Enemy) CreateHallOverPool()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, new VectorInt3(0, 20 * Level.FullClickHeight, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 6, 6, new VectorInt3(2, 16 * Level.FullClickHeight, 2), ceiling: 4 * Level.FullClickHeight);

        pool.Room.Properties.Type = RoomType.Water;
        hall.Portal(new RectangleInt2(3, 3, 6, 6), PortalDirection.Floor, pool.Room);

        MoveableInstance enemy = hall.Add(EnemyReachRig.Moveable(Baddy, 4, 4));
        return (builder.Build(), hall, enemy);
    }

    private static string Marked(EnemyReachPicture picture)
        => string.Join(", ", picture.Floor.Rooms.Select(static room => $"{room.Room.Name} {room.Tiles.Count}"));

    // A hall with 8 by 8 sectors of floor and an enemy in a corner.
    private static (Level Level, RoomBuilder Hall, MoveableInstance Enemy) CreateHall()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10);
        MoveableInstance enemy = hall.Add(EnemyReachRig.Moveable(Walker, 1, 1));

        return (builder.Build(), hall, enemy);
    }
}
