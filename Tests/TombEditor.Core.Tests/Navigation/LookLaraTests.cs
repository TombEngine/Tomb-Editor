using System.Numerics;
using TestSupport;
using TombEditor.Navigation;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Navigation;

/// <summary>
/// Where Lara stands in the picture of a look: on the floor beside what is shown, clear of the walls, or in the middle of a sector.
/// </summary>
[TestClass]
public sealed class LookLaraTests
{
    private const float Sector = Level.SectorSizeUnit;

    [TestMethod]
    public void SheStandsRightOfWhatTheCameraShows_OrOnTheOtherSideWhenAWallIsThere()
    {
        (Level level, _) = CreateRoom();
        var middle = new Vector3(3.5f * Sector, 0.0f, 3.5f * Sector);

        // Looking toward +Z, the right is +X; looking toward -Z it is -X.
        Assert.AreEqual(new LookLara(middle + new Vector3(500.0f + Sector / 4.0f, 0.0f, 0.0f), 180.0f), LookLara.Beside(level, Camera(middle, 0.0f), middle, 500.0f));
        Assert.AreEqual(middle.X - Sector / 4.0f, LookLara.Beside(level, Camera(middle, 180.0f), middle, 0.0f).Position.X, 0.1f);

        // The east wall begins at sector 7.
        Vector3 atTheWall = middle with { X = 6.9f * Sector };

        Assert.AreEqual(atTheWall.X - Sector / 4.0f, LookLara.Beside(level, Camera(atTheWall, 0.0f), atTheWall, 0.0f).Position.X, 0.1f);
    }

    [TestMethod]
    public void SheStandsOnTheFloor_NotAtTheHeightOfThePoint()
    {
        (Level level, Room room) = CreateRoom();
        var middle = new Vector3(3.5f * Sector, 700.0f, 3.5f * Sector);

        room.Sectors[3, 3].Floor.SetHeight(256);

        Assert.AreEqual(256.0f, LookLara.Beside(level, Camera(middle, 0.0f), middle, 0.0f).Position.Y);
        Assert.AreEqual(new Vector3(3.5f * Sector, 256.0f, 3.5f * Sector), LookLara.OnSector(Camera(middle, 0.0f), room, 3, 3)?.Position);
        Assert.IsNull(LookLara.OnSector(Camera(middle, 0.0f), room, 0, 3), "A border sector is a wall.");
        Assert.IsNull(LookLara.OnSector(Camera(middle, 0.0f), room, 8, 3), "The room has 8 sectors on X.");
    }

    [TestMethod]
    public void AnExactPlaceIsTakenAsItIs_AndSheLooksAtTheCameraOrToTheHeading()
    {
        var place = new Vector3(1000.0f, 640.0f, 2000.0f);
        LookCamera camera = Camera(place, 0.0f);

        Assert.AreEqual(new LookLara(place, 90.0f), LookLara.At(camera, place, 90.0f));
        Assert.AreEqual(place, LookLara.At(camera, place, null).Position);
        Assert.AreEqual(180.0f, LookLara.At(camera, place, null).HeadingDegrees, 0.1f, "The camera looks toward +Z.");
    }

    [TestMethod]
    public void SheStandsStill_WhateverTheFirstAnimationOfTheWadIs()
    {
        var lara = new WadMoveable(WadMoveableId.Lara);
        var standing = new WadAnimation { StateId = 2 };

        standing.KeyFrames.Add(new WadKeyFrame());
        lara.Animations.AddRange([new WadAnimation { StateId = 1 }, new WadAnimation { StateId = 2 }, standing]);
        lara.Animations[0].KeyFrames.Add(new WadKeyFrame());

        (Level level, _) = CreateRoom();

        Assert.IsNull(LookLara.FindStanding(level.Settings), "No wad has her.");

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        wad.Moveables.Add(lara.Id, lara);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));

        Assert.AreSame(standing, LookLara.FindStanding(level.Settings)?.Animations.Single());
        Assert.AreEqual(3, lara.Animations.Count, "The Lara of the wad stays as she is.");
    }

    private static LookCamera Camera(Vector3 target, float heading)
        => LookCamera.Create(target, heading, 20.0f, 3000.0f, 50.0f);

    private static (Level Level, Room Room) CreateRoom()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var room = new Room(level, 8, 8, Vector3.One, "Room") { Position = new VectorInt3(0, 0, 0) };

        level.Rooms[0] = room;

        return (level, room);
    }
}
