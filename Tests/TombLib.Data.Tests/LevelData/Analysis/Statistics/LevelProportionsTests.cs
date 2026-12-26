using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Analysis.Statistics;

/// <summary>
/// The proportions of small levels whose numbers can be counted by hand: the size of rooms, narrow and open places, steps and level pieces, platforms with open space below them against
/// raised blocks, textures, lights and audio triggers; and the levels that have little or nothing to measure.
/// </summary>
[TestClass]
public class LevelProportionsTests
{
    private const int Click = Level.FullClickHeight;

    [TestMethod]
    public void ABareBoxIsOneLevelPieceWithoutPlatforms()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        builder.AddRoom("Box", 8, 7, ceiling: 10 * Click);

        LevelNumbers numbers = LevelProportions.Measure(builder.Build());

        Assert.AreEqual((1, 0, 30), (numbers.Rooms, numbers.FlipRooms, numbers.FloorSectors));
        AssertValues(numbers,
            (LevelMeasure.UsualRoom, 30), (LevelMeasure.LargeRooms, 0), (LevelMeasure.LargestRoom, 30), (LevelMeasure.NarrowPlaces, 0), (LevelMeasure.WidePlaces, 0), (LevelMeasure.NarrowHeadroom, null),
            (LevelMeasure.OpenHeadroom, 10), (LevelMeasure.LongestWall, 6), (LevelMeasure.FloorSteps, 0), (LevelMeasure.CeilingSteps, 0), (LevelMeasure.LevelFloor, 30), (LevelMeasure.LevelCeiling, 30),
            (LevelMeasure.Platforms, 0), (LevelMeasure.TexturePieces, null), (LevelMeasure.TextureBreaks, null), (LevelMeasure.Lights, 0), (LevelMeasure.AudioTriggers, 0),
            (LevelMeasure.FixedCameras, 0), (LevelMeasure.Flybys, 0), (LevelMeasure.Enemies, 0), (LevelMeasure.Supplies, 0), (LevelMeasure.Secrets, 0));
    }

    [TestMethod]
    public void EveryMeasureHasOneNumber()
    {
        LevelNumbers numbers = LevelProportions.Measure(new LevelBuilder(TRVersion.Game.TR4).Build());

        CollectionAssert.AreEqual(Enum.GetValues<LevelMeasure>(), numbers.Numbers.Select(static number => number.Measure).ToArray());
    }

    [TestMethod]
    public void AnEmptyLevelHasNoNumbers()
    {
        LevelNumbers numbers = LevelProportions.Measure(new LevelBuilder(TRVersion.Game.TR4).Build());

        Assert.AreEqual((0, 0, 0), (numbers.Rooms, numbers.FlipRooms, numbers.FloorSectors));
        Assert.IsTrue(numbers.Numbers.All(static number => number.Value is null && number.Rooms.Count == 0));
    }

    [TestMethod]
    public void TwoRoomsThatAPortalJoinsAreOneSpace()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8, ceiling: 12 * Click);
        RoomBuilder corridor = builder.AddRoom("Corridor", 6, 3, new VectorInt3(6, 0, 3), ceiling: 6 * Click);

        hall.Portal(new RectangleInt2(7, 4, 7, 4), PortalDirection.WallPositiveX, corridor.Room);

        LevelNumbers numbers = LevelProportions.Measure(builder.Build());

        Assert.AreEqual((2, 40), (numbers.Rooms, numbers.FloorSectors));
        AssertValues(numbers, (LevelMeasure.UsualRoom, 20), (LevelMeasure.NarrowPlaces, 10), (LevelMeasure.NarrowHeadroom, 6), (LevelMeasure.OpenHeadroom, 12), (LevelMeasure.LevelFloor, 40),
            (LevelMeasure.LevelCeiling, 36));
    }

    [TestMethod]
    public void ASlabOverOpenSpaceIsAPlatform_AndARaisedBlockIsNone()
    {
        var slabs = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder ground = slabs.AddRoom("Ground", 7, 7, ceiling: 8 * Click);
        RoomBuilder gallery = slabs.AddRoom("Gallery", 7, 7, new VectorInt3(0, 8 * Click, 0), ceiling: 8 * Click);

        gallery.Portal(new RectangleInt2(1, 1, 5, 5), PortalDirection.Floor, ground.Room);
        gallery.Floor(new RectangleInt2(1, 1, 1, 5), Click);

        var blocks = new LevelBuilder(TRVersion.Game.TR4);

        blocks.AddRoom("Hall", 7, 7, ceiling: 16 * Click).Floor(new RectangleInt2(1, 1, 1, 5), 9 * Click);

        LevelNumbers withSlabs = LevelProportions.Measure(slabs.Build());
        LevelNumbers withBlocks = LevelProportions.Measure(blocks.Build());

        Assert.AreEqual((30, 25), (withSlabs.FloorSectors, withBlocks.FloorSectors), "Under the slab is floor too, and the open part of the gallery is none.");
        AssertValues(withSlabs, (LevelMeasure.Platforms, 16.7), (LevelMeasure.OpenHeadroom, 16));
        AssertValues(withBlocks, (LevelMeasure.Platforms, 0));
    }

    [TestMethod]
    public void AFloorBetweenTwoClosedStoreysIsNoPlatform()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        builder.AddRoom("Below", 5, 5, ceiling: 8 * Click);
        builder.AddRoom("Above", 5, 5, new VectorInt3(0, 9 * Click, 0), ceiling: 8 * Click);

        AssertValues(LevelProportions.Measure(builder.Build()), (LevelMeasure.Platforms, 0));
    }

    [TestMethod]
    public void AStepAndAVaultBreakTheFloorAndTheCeiling()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        builder.AddRoom("Room", 6, 4, ceiling: 8 * Click).Floor(new RectangleInt2(3, 1, 4, 2), Click).CeilingCorners(1, 1, 6 * Click, 8 * Click, 8 * Click, 6 * Click);

        // Ten pairs of neighbors: six along the four sectors of the two rows and four across them. The step crosses two of them; the ceiling of the vault is lower by half a slope beside two.
        AssertValues(LevelProportions.Measure(builder.Build()), (LevelMeasure.FloorSteps, 20), (LevelMeasure.CeilingSteps, 20), (LevelMeasure.LevelFloor, 4), (LevelMeasure.LevelCeiling, 7));
    }

    [TestMethod]
    public void FlipRoomsAndWaterAreNoFloor()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 5, 5);

        builder.AddRoom("Pool", 9, 9, new VectorInt3(20, 0, 0)).Room.Properties.Type = RoomType.Water;
        builder.Build();
        builder.AddFlipRoom(room.Room, 1);

        LevelNumbers numbers = LevelProportions.Measure(builder.Build());

        Assert.AreEqual((1, 1, 9), (numbers.Rooms, numbers.FlipRooms, numbers.FloorSectors));
    }

    [TestMethod]
    public void LightsAndAudioTriggersCount()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 7, 6);

        room.Add(new LightInstance(LightType.Point));
        room.Add(new LightInstance(LightType.Point) { Enabled = false });
        room.Add(new TriggerInstance(new RectangleInt2(1, 1, 2, 2)) { TargetType = TriggerTargetType.PlayAudio, Target = new TriggerParameterUshort(5) });
        room.Add(new TriggerInstance(new RectangleInt2(4, 1, 4, 1)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0) });

        AssertValues(LevelProportions.Measure(builder.Build()), (LevelMeasure.Lights, 5), (LevelMeasure.AudioTriggers, 1));
    }

    [TestMethod]
    public void CamerasEnemiesSuppliesAndSecretsCountOverTheWholeLevel()
    {
        const uint skeleton = 35;
        const uint smallMedipack = 369;
        const uint keyItem = 203;
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 8, 8);
        CameraInstance camera = room.Add(new CameraInstance());

        room.Add(Moveable(skeleton));
        room.Add(Moveable(smallMedipack));
        room.Add(Moveable(smallMedipack));
        room.Add(Moveable(keyItem));
        room.Add(new TriggerInstance(new RectangleInt2(1, 1, 1, 1)) { TargetType = TriggerTargetType.Camera, Target = camera });

        // Two cameras of one sequence are one flyby.
        room.Add(new FlybyCameraInstance { Sequence = 3, Number = 0 });
        room.Add(new FlybyCameraInstance { Sequence = 3, Number = 1 });

        // The first secret has two triggers, one for each way to it.
        foreach ((int x, ushort number) in new[] { (2, (ushort)0), (3, (ushort)0), (4, (ushort)1) })
            room.Add(new TriggerInstance(new RectangleInt2(x, 1, x, 1)) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(number) });

        AssertValues(LevelProportions.Measure(builder.Build()), (LevelMeasure.FixedCameras, 1), (LevelMeasure.Flybys, 1), (LevelMeasure.Enemies, 1), (LevelMeasure.Supplies, 2), (LevelMeasure.Secrets, 2));

        static MoveableInstance Moveable(uint id) => new() { WadObjectId = new WadMoveableId(id) };
    }

    [TestMethod]
    public void ThePiecesOfATextureAndTheEdgesWhereItBreaksCount()
    {
        const int tile = 64;
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Room", 6, 3);
        Level level = builder.Build();
        var page = new TexturePictures.Picture(TexturePictures.ColoredTiles(2 * tile, tile, tile));

        // The page has two tiles of two colors. One row of four floors: the first tile twice, then the second one twice.
        for (int x = 1; x <= 4; x++)
        {
            int left = x <= 2 ? 0 : tile;

            room.Room.Sectors[x, 1].SetFaceTexture(SectorFace.Floor, new TextureArea
            {
                Texture = page,
                TexCoord0 = new(left, 0),
                TexCoord1 = new(left + tile, 0),
                TexCoord2 = new(left + tile, tile),
                TexCoord3 = new(left, tile)
            });
        }

        LevelNumbers numbers = LevelProportions.Measure(level);

        AssertValues(numbers, (LevelMeasure.TexturePieces, 2));
        Assert.IsTrue(ValueOf(numbers, LevelMeasure.TextureBreaks) is > 0 and <= 100);
    }

    [TestMethod]
    public void TheRoomsOutsideARangeAreThoseThatPullTheNumber()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room small = builder.AddRoom("Small", 4, 4).Room;
        Room large = builder.AddRoom("Large", 12, 12, new VectorInt3(20, 0, 0)).Room;
        Room larger = builder.AddRoom("Larger", 14, 14, new VectorInt3(40, 0, 0)).Room;
        LevelNumbers numbers = LevelProportions.Measure(builder.Build());
        LevelNumber usual = numbers.Numbers.Single(static number => number.Measure == LevelMeasure.UsualRoom);
        LevelNumber share = numbers.Numbers.Single(static number => number.Measure == LevelMeasure.LargeRooms);
        LevelNumber largest = numbers.Numbers.Single(static number => number.Measure == LevelMeasure.LargestRoom);

        CollectionAssert.AreEqual(new[] { larger, large }, usual.RoomsOutside(new MeasureRange(5, 6, 11)).Select(static room => room.Room).ToArray());
        CollectionAssert.AreEqual(new[] { small, large }, usual.RoomsOutside(new MeasureRange(101, 110, 120)).Select(static room => room.Room).ToArray());
        CollectionAssert.AreEqual(new[] { larger, large }, share.RoomsOutside(new MeasureRange(0, 1, 2)).Select(static room => room.Room).ToArray(), "The rooms over the limit, not over the range.");
        Assert.AreEqual(0, usual.RoomsOutside(new MeasureRange(5, 50, 100)).Count(), "A number in the range needs no rooms.");
        Assert.AreEqual(0, largest.RoomsOutside(new MeasureRange(200, 210, 220)).Count(), "No room makes the largest one small.");
    }

    [TestMethod]
    public void MeasuringChangesNothing()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        builder.AddRoom("Room", 6, 6).Floor(new RectangleInt2(2, 2, 3, 3), 2 * Click);

        Level level = builder.Build();
        SectorSurface before = level.Rooms[0].Sectors[2, 2].Floor;
        LevelNumbers first = LevelProportions.Measure(level);
        LevelNumbers second = LevelProportions.Measure(level);

        Assert.AreEqual(before, level.Rooms[0].Sectors[2, 2].Floor);
        CollectionAssert.AreEqual(first.Numbers.Select(static number => number.Value).ToArray(), second.Numbers.Select(static number => number.Value).ToArray());
    }

    private static double? ValueOf(LevelNumbers numbers, LevelMeasure measure)
        => numbers.Numbers.Single(number => number.Measure == measure).Value;

    private static void AssertValues(LevelNumbers numbers, params (LevelMeasure Measure, double? Value)[] expected)
    {
        foreach ((LevelMeasure measure, double? value) in expected)
            Assert.AreEqual(value, ValueOf(numbers, measure), measure.ToString());
    }
}
