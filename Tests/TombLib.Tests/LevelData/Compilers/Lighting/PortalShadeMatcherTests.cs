using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.Lighting;

namespace TombLib.Tests.LevelData.Compilers.Lighting;

/// <summary>
/// Which vertices take part in one color at a portal. Several rooms can have a vertex at one place, for example where two pairs of rooms stand corner to
/// corner. Only the rooms that a portal joins there fade into each other, so the light outside does not reach a room that has no opening to it.
/// </summary>
[TestClass]
public class PortalShadeMatcherTests
{
    private const uint Dark = 4;
    private const uint Bright = 30;

    [TestMethod]
    public void TwoPairsOfRoomsThatTouchWithoutAPortalBetweenThem_KeepTheirOwnLight()
    {
        uint?[] colors = Match(new TestRoom(Dark, 1), new TestRoom(Dark, 0), new TestRoom(Bright, 3), new TestRoom(Bright, 2));

        CollectionAssert.AreEqual(new uint?[] { Dark, Dark, Bright, Bright }, colors);
    }

    [TestMethod]
    public void ARoomWhosePortalLeadsToARoomWithoutAVertexThere_KeepsItsLight()
    {
        var emptyRoom = new TestRoom(Dark, 0) { HasVertex = false };
        uint?[] colors = Match(new TestRoom(Dark, 1), emptyRoom, new TestRoom(Bright, 3), new TestRoom(Bright, 2));

        Assert.IsNull(colors[0]);
    }

    [TestMethod]
    public void RoomsThatMeetByWayOfAnotherRoom_ShareOneColor()
    {
        uint?[] colors = Match(new TestRoom(Dark, 1), new TestRoom(Dark, 0, 2), new TestRoom(Bright, 1));

        Assert.IsNotNull(colors[0]);
        Assert.AreEqual(colors[0], colors[1]);
        Assert.AreEqual(colors[0], colors[2]);
    }

    [TestMethod]
    public void TheOrderOfTheRoomsDecidesTheSharedColor_SoThatALevelKeepsItsLookWhenItIsCompiledAgain()
    {
        // The room that comes first has three quarters of the color, and the other one a quarter, rounded down at each step.
        CollectionAssert.AreEqual(new uint?[] { 10, 10 }, Match(new TestRoom(Dark, 1), new TestRoom(Bright, 0)));
        CollectionAssert.AreEqual(new uint?[] { 23, 23 }, Match(new TestRoom(Bright, 1), new TestRoom(Dark, 0)));

        // In a chain of three rooms the middle one is blended last. It has nine sixteenths, the last room four and the first room three.
        CollectionAssert.AreEqual(new uint?[] { 18, 18, 18 }, Match(new TestRoom(Dark, 1), new TestRoom(Bright, 0, 2), new TestRoom(Dark, 1)));
        CollectionAssert.AreEqual(new uint?[] { 10, 10, 10 }, Match(new TestRoom(Dark, 1), new TestRoom(Dark, 0, 2), new TestRoom(Bright, 1)));
    }

    [TestMethod]
    public void AFlipRoom_TakesTheColorOfTheRoomBesideIt_NotThatOfAPairThatItOnlyTouches()
    {
        uint?[] colors = Match(
            new TestRoom(Bright, 1),
            new TestRoom(Bright, 0),
            new TestRoom(Dark),
            new TestRoom(Dark, 2) { FlippedRoom = 4 },
            new TestRoom(Bright, 2) { IsFlipped = true });

        Assert.AreEqual(Dark, colors[4]);
    }

    [TestMethod]
    public void FlipRoomsThatOnlyTouch_KeepTheirOwnLight()
    {
        TestRoom flippedDark = new(Dark, 5) { IsFlipped = true }, flippedBright = new(Bright, 7) { IsFlipped = true };

        uint?[] colors = Match(
            new TestRoom(Dark) { FlippedRoom = 4 },
            new TestRoom(Dark) { FlippedRoom = 5 },
            new TestRoom(Bright) { FlippedRoom = 6 },
            new TestRoom(Bright) { FlippedRoom = 7 },
            flippedDark,
            flippedDark with { Neighbors = [4] },
            flippedBright,
            flippedBright with { Neighbors = [6] });

        CollectionAssert.AreEqual(new uint?[] { Dark, Dark, Bright, Bright }, colors[4..]);
    }

    // Matches rooms that all have one vertex at the same place, and gets the brightness that each vertex got.
    private static uint?[] Match(params TestRoom[] rooms)
    {
        List<ShadeMatchRoom<uint>> compiledRooms = [.. rooms.Select(Compile)];
        var matcher = new PortalShadeMatcher<uint>(ClassicShadeColorRules.For(new LevelSettings { GameVersion = TRVersion.Game.TR4 }));

        matcher.Match(compiledRooms);

        return [.. compiledRooms.Select(room => room.Positions.Length > 0 && matcher.TryGetColor(room, 0, out uint color) ? color & 0x1f : (uint?)null)];
    }

    private static ShadeMatchRoom<uint> Compile(TestRoom room) => new()
    {
        InterpolationMode = RoomLightInterpolationMode.Default,
        IsWater = false,
        AlternateKind = room.IsFlipped ? AlternateKind.AlternateRoom : room.FlippedRoom is null ? AlternateKind.NotAlternated : AlternateKind.BaseRoom,
        AlternateGroup = room.IsFlipped || room.FlippedRoom is not null ? 1 : 0,
        AlternateRoom = room.FlippedRoom ?? -1,
        X = 0,
        Z = 0,
        Portals = [.. room.Neighbors.Select(neighbor => new ShadeMatchPortal(neighbor,
            [new VectorInt3(0, 0, 0), new VectorInt3(0, 1024, 0), new VectorInt3(0, 1024, 1024), new VectorInt3(0, 0, 1024)], PortalOpacity.None))],
        Positions = room.HasVertex ? [Vector3.Zero] : [],
        Colors = room.HasVertex ? [room.Brightness | room.Brightness << 5 | room.Brightness << 10] : []
    };

    /// <summary>A room with a gray vertex, and the indices of the rooms that its portals lead to.</summary>
    private sealed record TestRoom(uint Brightness, params int[] Neighbors)
    {
        public bool HasVertex { get; init; } = true;

        public bool IsFlipped { get; init; }

        public int? FlippedRoom { get; init; }
    }
}
