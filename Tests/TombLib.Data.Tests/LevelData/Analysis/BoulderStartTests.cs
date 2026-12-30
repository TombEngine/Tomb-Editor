using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Analysis;

/// <summary>Which boulders the game stops in the frame in which they start: the ones with a higher floor, a wall or a low ceiling at the distance that each engine looks at.</summary>
[TestClass]
public class BoulderStartTests
{
    private const int Click = Level.FullClickHeight;
    private const int Size = 9;
    private const int High = 40 * Click;

    // The collision box of the model that is asked, 700 units high and 600 units deep.
    private static readonly BoundingBox s_box = new(new Vector3(-350, 0, -300), new Vector3(350, 700, 300));

    private static readonly RectangleInt2 s_inside = new(1, 1, Size - 2, Size - 2);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38u, 512)]
    [DataRow(TRVersion.Game.TR1X, 38u, 512)]
    [DataRow(TRVersion.Game.TR2, 60u, 384)]
    [DataRow(TRVersion.Game.TR2, 83u, 1024)]
    [DataRow(TRVersion.Game.TR2X, 101u, 1024)]
    [DataRow(TRVersion.Game.TR3, 88u, 320)]
    [DataRow(TRVersion.Game.TR3, 89u, 1088)]
    [DataRow(TRVersion.Game.TR3, 112u, 1024)]
    [DataRow(TRVersion.Game.TR3X, 88u, 320)]
    [DataRow(TRVersion.Game.TR3X, 126u, 1024)]
    [DataRow(TRVersion.Game.TombEngine, 433u, 320)]
    [DataRow(TRVersion.Game.TombEngine, 434u, 1088)]
    [DataRow(TRVersion.Game.TombEngine, 468u, 320)]
    [DataRow(TRVersion.Game.TombEngine, 469u, 600)]
    public void AHigherFloorOrAWallAtItsDistance_StopsIt(TRVersion.Game game, uint slot, int distance)
    {
        RoomBuilder room = CreateRoom(game, High);
        var ahead = new RectangleInt2(6, 1, 7, 7);
        const float Border = 6.0f * Level.SectorSizeUnit;

        room.Floor(ahead, 1);
        AssertAtTheBorder("a floor that is a little higher");

        room.Floor(ahead, -20 * Click);
        Assert.IsTrue(Rolls(room, slot, new Vector3(Border - distance + 2, 0, 4600), 90.0f), "a deep edge");

        room.Walls(ahead);
        AssertAtTheBorder("a wall");

        void AssertAtTheBorder(string message)
        {
            Assert.IsTrue(Rolls(room, slot, new Vector3(Border - distance - 2, 0, 4600), 90.0f), message + " that is farther away");
            Assert.IsFalse(Rolls(room, slot, new Vector3(Border - distance + 2, 0, 4600), 90.0f), message);
            Assert.IsTrue(Rolls(room, slot, new Vector3(Border - distance + 2, 0, 4600), 270.0f), message + " behind it");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38u)]
    [DataRow(TRVersion.Game.TR2, 60u)]
    [DataRow(TRVersion.Game.TR3, 88u)]
    [DataRow(TRVersion.Game.TombEngine, 433u)]
    public void ItRollsDownASlopeAndAlongIt_ButNotUp(TRVersion.Game game, uint slot)
    {
        RoomBuilder room = CreateRoom(game, High);
        room.FloorSlope(s_inside, Direction.PositiveX, Click);
        Vector3 middle = new(4.5f * Level.SectorSizeUnit, 3.5f * Click, 4.5f * Level.SectorSizeUnit);

        foreach ((float turn, bool rolls) in new[] { (0.0f, true), (180.0f, true), (270.0f, true), (200.0f, true), (90.0f, false), (20.0f, false), (160.0f, false) })
            Assert.AreEqual(rolls, Rolls(room, slot, middle, turn), turn.ToString());

        // It falls first, and then the same is ahead.
        Assert.IsFalse(Rolls(room, slot, middle + new Vector3(0, 10 * Click, 0), 90.0f));
        Assert.IsTrue(Rolls(room, slot, middle + new Vector3(0, 10 * Click, 0), 270.0f));
    }

    // The least height ahead, above a floor there that is one click lower than the one of the boulder.
    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 38u, 1)]
    [DataRow(TRVersion.Game.TR1X, 38u, 768)]
    [DataRow(TRVersion.Game.TR2, 60u, 768)]
    [DataRow(TRVersion.Game.TR3X, 88u, 768)]
    [DataRow(TRVersion.Game.TR3, 88u, 832 + Click)]
    [DataRow(TRVersion.Game.TR3, 89u, 2112 + Click)]
    [DataRow(TRVersion.Game.TR3, 126u, 1024 + Click)]
    [DataRow(TRVersion.Game.TombEngine, 433u, 832 + Click)]
    [DataRow(TRVersion.Game.TombEngine, 434u, 2112 + Click)]
    [DataRow(TRVersion.Game.TombEngine, 469u, 700 + Click)]
    public void ALowCeilingAheadStopsIt_InTheEnginesThatLookAtIt(TRVersion.Game game, uint slot, int least)
    {
        RoomBuilder room = CreateRoom(game, High);
        var ahead = new RectangleInt2(5, 1, 7, 7);
        var position = new Vector3((5.0f * Level.SectorSizeUnit) - 200.0f, 0, 4600);
        room.Floor(ahead, -Click);

        room.Ceiling(ahead, least - Click);
        Assert.IsTrue(Rolls(room, slot, position, 90.0f));

        if (least <= 1)
            return;

        room.Ceiling(ahead, least - Click - 1);
        Assert.IsFalse(Rolls(room, slot, position, 90.0f));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 88u, false)]
    [DataRow(TRVersion.Game.TombEngine, 433u, true)]
    public void AHangingBoulderLooksAtTheCeilingAtOnceOrAfterItsFall(TRVersion.Game game, uint slot, bool rolls)
    {
        RoomBuilder room = CreateRoom(game, 20 * Click);
        room.Ceiling(new RectangleInt2(5, 1, 7, 7), 8 * Click);

        Assert.AreEqual(rolls, Rolls(room, slot, new Vector3((5.0f * Level.SectorSizeUnit) - 200.0f, 12 * Click, 4600), 90.0f));
    }

    [TestMethod]
    public void AWallWithADoorwayIsNoObstacle_AndTheNextDoorwayNeither()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR3);
        RoomBuilder room = builder.AddRoom("Room", Size, Size, ceiling: High);
        RoomBuilder between = builder.AddRoom("Between", 3, Size, new VectorInt3(Size - 2, 0, 0), ceiling: High);
        RoomBuilder last = builder.AddRoom("Last", Size, Size, new VectorInt3(Size - 1, 0, 0), ceiling: High);
        PortalInstance first = room.Portal(new RectangleInt2(Size - 1, 1, Size - 1, Size - 2), PortalDirection.WallPositiveX, between.Room);
        between.Portal(new RectangleInt2(2, 1, 2, Size - 2), PortalDirection.WallPositiveX, last.Room);

        // The big boulder looks over the whole sector of the room between.
        var position = new Vector3((8.0f * Level.SectorSizeUnit) - 50.0f, 0, 4600);
        Assert.IsTrue(Rolls(room, 89, position, 90.0f));
        Assert.IsTrue(Rolls(room, 88, position, 90.0f));

        last.Floor(s_inside, Click);
        Assert.IsFalse(Rolls(room, 89, position, 90.0f), "The step is in the last room.");
        Assert.IsTrue(Rolls(room, 88, position, 90.0f));

        first.Opacity = PortalOpacity.SolidFaces;
        Assert.IsFalse(Rolls(room, 88, position, 90.0f), "Nobody can pass this doorway.");
    }

    private static bool Rolls(RoomBuilder room, uint slot, Vector3 position, float turn)
    {
        var model = new WadMoveable(new WadMoveableId(slot));
        var animation = new WadAnimation();
        animation.KeyFrames.Add(new WadKeyFrame { BoundingBox = s_box });
        model.Animations.Add(animation);

        Level level = room.Room.Level;
        var space = new LevelSpace(level);
        (float sin, float cos) = MathF.SinCos(float.DegreesToRadians(turn));
        var sector = new VectorInt2((int)(position.X / Level.SectorSizeUnit), (int)(position.Z / Level.SectorSizeUnit));
        var fraction = new Vector2(position.X, position.Z) / Level.SectorSizeUnit - new Vector2(sector.X, sector.Y);
        float ground = space.ColumnAt(new RoomCell(room.Room, sector.X, sector.Y), fraction.X, fraction.Y).Floor;

        return BoulderStart.Rolls(space, room.Room, position, ground, new Vector2(sin, cos), level.Settings.Engine.Objects.OpeningMoveables.Rolling[slot].Fit(model));
    }

    private static RoomBuilder CreateRoom(TRVersion.Game game, int ceiling)
        => new LevelBuilder(game).AddRoom("Room", Size, Size, ceiling: ceiling);
}
