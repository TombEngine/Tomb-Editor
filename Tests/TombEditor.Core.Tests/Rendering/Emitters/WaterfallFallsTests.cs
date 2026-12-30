using System;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombEditor.Rendering.Emitters;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>How far the drops of a waterfall emitter fall, by the rooms and the bridges under it.</summary>
[TestClass]
public sealed class WaterfallFallsTests
{
    private const uint WaterfallSlot = 1088;
    private const uint FlatBridge = 1340;
    private const uint TiltedBridge = 1344;

    // An emitter lifts its drops a little.
    private const float Lift = 64.0f;

    private static readonly RectangleInt2 s_middle = new(1, 1, 4, 4);

    [TestMethod]
    public void TheDropsEndOnTheFloor()
    {
        MoveableInstance emitter = Place(CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine)), new Vector3(2560.0f, 2048.0f, 2560.0f));
        AssertDepths(2048.0f + Lift, Find(emitter));
    }

    [TestMethod]
    [DataRow(RoomType.Normal, 2048.0f + 3072.0f + Lift)]
    [DataRow(RoomType.Water, 2048.0f + Lift)]
    [DataRow(RoomType.Quicksand, 0.0f, DisplayName = "The game does not find the surface of quicksand")]
    public void TheDropsFallThroughAPortal(RoomType type, float depth)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder upper = CreateRoom(builder);
        RoomBuilder lower = CreateRoom(builder, -3072);
        upper.Portal(s_middle, PortalDirection.Floor, lower.Room);
        lower.Room.Properties.Type = type;

        AssertDepths(depth, Find(Place(upper, new Vector3(2560.0f, 2048.0f, 2560.0f))));
    }

    [TestMethod]
    public void TheViewOfTheFlipRoomsHasTheirWater()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder upper = CreateRoom(builder);
        RoomBuilder lower = CreateRoom(builder, -3072);
        upper.Portal(s_middle, PortalDirection.Floor, lower.Room);
        builder.AddFlipRoom(lower.Room, 1).Room.Properties.Type = RoomType.Water;
        MoveableInstance emitter = Place(upper, new Vector3(2560.0f, 2048.0f, 2560.0f));

        AssertDepths(5120.0f + Lift, Find(emitter));
        AssertDepths(2048.0f + Lift, Find(emitter, isFlipped: true));
    }

    [TestMethod]
    public void EachPartOfTheRowHasItsOwnFloor()
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine));

        // A step of two clicks, and a diagonal step beside it whose half is as high.
        room.Floor(new RectangleInt2(1, 2, 1, 2), 512);
        room.FloorCorners(2, 2, 512, 512, 512, 0, DiagonalSplit.XpZp).StepHalf(2, 2, floor: true, 0, 0);

        // The row goes over three sectors a little before their middle.
        float[] depths = Find(Place(room, new Vector3(2560.0f, 2048.0f, 2400.0f), ocb: 12)).Depths;

        Assert.AreEqual(24, depths.Length);
        Assert.IsTrue(depths[..8].All(static depth => depth == 1536.0f + Lift), string.Join(' ', depths));
        Assert.IsTrue(depths[16..].All(static depth => depth == 2048.0f + Lift), string.Join(' ', depths));

        // The diagonal divides the sector between them into a high and a low part.
        Assert.AreEqual(2, depths[8..16].Distinct().Count(), string.Join(' ', depths));
        Assert.IsTrue(depths[8..16].All(static depth => depth is 1536.0f + Lift or 2048.0f + Lift));
    }

    [TestMethod]
    public void ABridgeStopsTheDrops()
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine));
        MoveableInstance emitter = Place(room, new Vector3(2560.0f, 2048.0f, 2560.0f));
        MoveableInstance bridge = room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(FlatBridge), Position = new Vector3(2560.0f, 1024.0f, 2560.0f) });
        AssertDepths(1024.0f + Lift, Find(emitter));

        // From one side of the sector to the other, the tilted one goes down by four clicks.
        bridge.WadObjectId = new WadMoveableId(TiltedBridge);
        float[] depths = Find(emitter).Depths;
        Assert.AreEqual(7.0f / 8.0f * 1024.0f, depths.Max() - depths.Min(), 2.0f);

        // One over the emitter does nothing.
        bridge.Position = bridge.Position with { Y = 3584.0f };
        AssertDepths(2048.0f + Lift, Find(emitter));
    }

    // The drops start 2048 units over the opening, and the lower room is 3072 units high.
    [TestMethod]
    [DataRow(false, -1024.0f, RoomType.Normal, 3072.0f)]
    [DataRow(false, 512.0f, RoomType.Normal, 1536.0f, DisplayName = "A bridge of the lower room over the opening")]
    [DataRow(true, 512.0f, RoomType.Normal, 1536.0f)]
    [DataRow(true, -1024.0f, RoomType.Normal, 3072.0f, DisplayName = "A bridge of the upper room under the opening")]
    [DataRow(false, 256.0f, RoomType.Water, 1792.0f, DisplayName = "A bridge of the pool over the water")]
    [DataRow(true, -1024.0f, RoomType.Water, 2048.0f, DisplayName = "Under water a bridge does not count")]
    public void ABridgeOfTheRoomAboveOrBelowStopsTheDrops(bool isOfTheUpperRoom, float height, RoomType type, float depth)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder upper = CreateRoom(builder);
        RoomBuilder lower = CreateRoom(builder, -3072);
        upper.Portal(s_middle, PortalDirection.Floor, lower.Room);
        lower.Room.Properties.Type = type;

        (isOfTheUpperRoom ? upper : lower).Add(new MoveableInstance
        {
            WadObjectId = new WadMoveableId(FlatBridge),
            Position = new Vector3(2560.0f, isOfTheUpperRoom ? height : height + 3072.0f, 2560.0f)
        });

        AssertDepths(depth + Lift, Find(Place(upper, new Vector3(2560.0f, 2048.0f, 2560.0f))));
    }

    [TestMethod]
    [DataRow(RoomType.Water)]
    [DataRow(RoomType.Quicksand)]
    public void UnderWaterTheDropsEndWhereTheyStart(RoomType type)
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine));
        room.Room.Properties.Type = type;
        AssertDepths(0.0f, Find(Place(room, new Vector3(2560.0f, 2048.0f, 2560.0f))));
    }

    // 18720 units is as deep as the game looks.
    [TestMethod]
    [DataRow(18432, 18432.0f + Lift)]
    [DataRow(19456, 0.0f)]
    public void WithoutAFloorInReachTheDropsEndWhereTheyStart(int height, float depth)
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine), ceiling: height + 1024);
        AssertDepths(depth, Find(Place(room, new Vector3(2560.0f, height, 2560.0f))));
    }

    [TestMethod]
    public void OnlyTheRoomOfTheEmitterHasDrops()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = CreateRoom(builder);
        RoomBuilder next = builder.AddRoom("Next", 4, 6, new VectorInt3(4, 0, 0), ceiling: 5120);
        room.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, next.Room);

        // The row goes from two sectors beside the room to three beyond its doorway: four sectors of the room, two of the next one, and walls.
        float[] depths = Find(Place(room, new Vector3(3072.0f, 2048.0f, 2560.0f), ocb: 40)).Depths;

        Assert.AreEqual(80, depths.Length);
        Assert.IsTrue(depths[..24].All(static depth => depth < 0.0f), string.Join(' ', depths));
        Assert.IsTrue(depths[24..56].All(static depth => depth == 2048.0f + Lift), string.Join(' ', depths));
        Assert.IsTrue(depths[56..72].All(static depth => depth == 0.0f), string.Join(' ', depths));
        Assert.IsTrue(depths[72..].All(static depth => depth < 0.0f), string.Join(' ', depths));
    }

    [TestMethod]
    public void ARowCanGoThroughSeveralDoorways()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = CreateRoom(builder);
        RoomBuilder next = builder.AddRoom("Next", 4, 6, new VectorInt3(4, 0, 0), ceiling: 5120);
        RoomBuilder last = builder.AddRoom("Last", 4, 6, new VectorInt3(6, 0, 0), ceiling: 5120);
        room.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, next.Room);
        next.Portal(new RectangleInt2(3, 1, 3, 4), PortalDirection.WallPositiveX, last.Room);

        // Four sectors of the room, two of the next one, two of the last one, and walls.
        float[] depths = Find(Place(room, new Vector3(3072.0f, 2048.0f, 2560.0f), ocb: 56)).Depths;

        Assert.AreEqual(112, depths.Length);
        Assert.IsTrue(depths[40..72].All(static depth => depth == 2048.0f + Lift), string.Join(' ', depths));
        Assert.IsTrue(depths[72..104].All(static depth => depth == 0.0f), string.Join(' ', depths));
        Assert.IsTrue(depths[104..].All(static depth => depth < 0.0f), string.Join(' ', depths));
    }

    [TestMethod]
    public void TheGameLooksALittleForwards()
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine), ceiling: 9216);
        room.Floor(new RectangleInt2(1, 3, 4, 4), 1024);

        // The line goes forward by 1200 units on 18720, so after seven sectors it is over the step in front of the emitter.
        MoveableInstance emitter = Place(room, new Vector3(2560.0f, 8192.0f, 2972.0f));
        AssertDepths(7168.0f + Lift, Find(emitter));

        emitter.RotationY = 180.0f;
        AssertDepths(8192.0f + Lift, Find(emitter));
    }

    [TestMethod]
    public void TheFloorIsLookedForOnlyAfterAChange()
    {
        RoomBuilder room = CreateRoom(new LevelBuilder(TRVersion.Game.TombEngine));
        MoveableInstance emitter = Place(room, new Vector3(2560.0f, 2048.0f, 2560.0f));
        var falls = new WaterfallFalls();
        WaterfallFall first = Find(emitter, falls: falls);

        room.Floor(s_middle, 1024);
        Assert.AreSame(first, Find(emitter, falls: falls));

        falls.Forget();
        AssertDepths(1024.0f + Lift, Find(emitter, falls: falls));

        // A change of the emitter needs no word.
        emitter.Position += Vector3.UnitY * 512.0f;
        AssertDepths(1536.0f + Lift, Find(emitter, falls: falls));
        emitter.Ocb = 8;
        Assert.AreEqual(16, Find(emitter, falls: falls).Depths.Length);
    }

    private static RoomBuilder CreateRoom(LevelBuilder builder, int height = 0, int ceiling = 5120)
        => builder.AddRoom($"Room {height}", 6, 6, new VectorInt3(0, height, 0), ceiling: height < 0 ? -height : ceiling);

    private static MoveableInstance Place(RoomBuilder room, Vector3 position, short ocb = 4)
        => room.Add(new MoveableInstance { WadObjectId = new WadMoveableId(WaterfallSlot), Position = position, Ocb = ocb });

    private static WaterfallFall Find(MoveableInstance emitter, bool isFlipped = false, WaterfallFalls? falls = null)
    {
        EmitterLook look = EmitterLook.Of(emitter)!.Value;
        return (falls ?? new WaterfallFalls()).Get(emitter, look.Waterfall!.Value, emitter.WorldPosition + look.Offset, isFlipped);
    }

    private static void AssertDepths(float expected, WaterfallFall actual)
        => Assert.IsTrue(actual.Depths.All(depth => MathF.Abs(depth - expected) < 0.01f), $"{expected} was expected, and it is {string.Join(' ', actual.Depths)}.");
}
