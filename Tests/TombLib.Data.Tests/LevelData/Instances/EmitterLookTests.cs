using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using static TombLib.LevelData.EmitterEffect;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>What the emitters show, by engine, slot, OCB and rotation.</summary>
[TestClass]
public class EmitterLookTests
{
    private const uint FlameOfTr3 = 330;
    private const uint FlameOfTr4 = 143;
    private const uint FlameOfTr5 = 121;
    private const uint FlameOfTombEngine = 359;
    private const uint WhiteSmokeOfTr4 = 380;
    private const uint WhiteSmokeOfTr5 = 363;
    private const uint WhiteSmokeOfTombEngine = 1020;
    private const uint WaterfallOfTombEngine = 1088;
    private const uint FirefliesOfTombEngine = 1089;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 179u)]
    [DataRow(TRVersion.Game.TR1X, 179u)]
    [DataRow(TRVersion.Game.TR2, 253u)]
    [DataRow(TRVersion.Game.TR2X, 253u)]
    public void TheFirstGamesShowTheSpriteAtThePlaceOfTheEmitter(TRVersion.Game game, uint slot)
        => Assert.AreEqual(new EmitterLook(FlameSprite, Vector3.Zero), Look(game, slot));

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheThirdGameHasAFireATorchAGridAndASideFlame(TRVersion.Game game)
    {
        Assert.AreEqual(new EmitterLook(Fire, Vector3.Zero), Look(game, FlameOfTr3));
        AssertLook(TorchFire, 1.0f, new Vector3(288.0f, 0.0f, 0.0f), Look(game, FlameOfTr3 + 1, rotationY: 90.0f));
        Assert.AreEqual(new EmitterLook(EmitterEffect.FlameGrid, Vector3.Zero), Look(game, FlameOfTr3 + 2));

        // The side flame starts inside of the wall behind which it blows, and comes back to the emitter.
        EmitterLook? side = Look(game, FlameOfTr3 + 3, rotationY: 90.0f);
        AssertLook(EmitterEffect.SideFlame, 1.0f, new Vector3(640.0f, 0.0f, 0.0f), side);
        AssertNear(-Vector3.UnitX, side!.Value.Jet!.Value.Direction);
        Assert.IsFalse(side.Value.Jet.Value.IsSteady);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, FlameOfTr4)]
    [DataRow(TRVersion.Game.TRNG, FlameOfTr4)]
    [DataRow(TRVersion.Game.TR5, FlameOfTr5)]
    public void TheOcbSetsTheSizeOfTheFiresOfTheFourthGeneration(TRVersion.Game game, uint slot)
    {
        var inFront = new Vector3(0.0f, 64.0f, 256.0f);

        AssertLook(Fire, 1.0f, Vector3.Zero, Look(game, slot));
        AssertLook(Fire, 0.5f, inFront, Look(game, slot + 1));
        AssertLook(Fire, 0.25f, inFront, Look(game, slot + 1, 1));
        AssertLook(Fire, 0.5f, new Vector3(0.0f, 64.0f, 0.0f), Look(game, slot + 1, 123));
        Assert.IsNull(Look(game, slot + 1, -3), "A flip of the rooms.");
        Assert.AreEqual(game == TRVersion.Game.TR5 ? null : MovingFire, Look(game, slot + 1, 2)?.Effect);

        Assert.AreEqual(EmitterEffect.FlameGrid, Look(game, slot + 2)?.Effect);
        Assert.IsNull(Look(game, slot + 2, 2), "Lightning.");
    }

    [TestMethod]
    [DataRow(0, 1.0f)]
    [DataRow(1, 0.5f)]
    [DataRow(3, 0.25f)]
    [DataRow(4, 0.125f)]
    [DataRow(9, 1.0f)]
    public void TombEngineHasMoreSizes(int ocb, float size)
        => AssertLook(Fire, size, new Vector3(-256.0f, 64.0f, 0.0f), Look(TRVersion.Game.TombEngine, FlameOfTombEngine + 1, ocb, 270.0f));

    [TestMethod]
    public void OnlyAnEmitterThatLooksAlongAnAxisIsMovedAway()
    {
        AssertLook(Fire, 0.5f, new Vector3(0.0f, 64.0f, -256.0f), Look(TRVersion.Game.TR4, FlameOfTr4 + 1, 0, 180.0f));
        AssertLook(Fire, 0.5f, new Vector3(0.0f, 64.0f, 0.0f), Look(TRVersion.Game.TR4, FlameOfTr4 + 1, 0, 45.0f));
    }

    [TestMethod]
    [DataRow(-2, 0.0f, true, 0, 0)]
    [DataRow(-7, 512.0f, true, 0, 0)]
    [DataRow(-3, 0.0f, false, 60, 123)]
    [DataRow(-19, 0.0f, false, 60, 91)]
    public void ANegativeOcbMakesAJetThatBlowsBackwards(int ocb, float forward, bool isSteady, int shortestPause, int longestPause)
    {
        EmitterLook? look = Look(TRVersion.Game.TR4, FlameOfTr4, ocb, 90.0f);
        AssertLook(FlameJet, 1.0f, new Vector3(forward, 0.0f, 0.0f), look);

        EmitterJet jet = look!.Value.Jet!.Value;
        AssertNear(-Vector3.UnitX, jet.Direction);
        Assert.AreEqual((isSteady, shortestPause, longestPause), (jet.IsSteady, jet.ShortestPause, jet.LongestPause));
    }

    [TestMethod]
    public void AJetGoesUpwardsOrWhereTheGameLetsIt()
    {
        AssertNear(Vector3.UnitY, Direction(TRVersion.Game.TR4, FlameOfTr4, -1, 90.0f));
        AssertNear(Vector3.UnitX, Direction(TRVersion.Game.TR4, FlameOfTr4, -2, 45.0f));

        // Tomb Engine takes every angle.
        float diagonal = MathF.Sqrt(0.5f);
        AssertNear(new Vector3(-diagonal, 0.0f, -diagonal), Direction(TRVersion.Game.TombEngine, FlameOfTombEngine, -2, 45.0f));
        AssertNear(-Vector3.UnitY, Direction(TRVersion.Game.TombEngine, FlameOfTombEngine, -2, 0.0f, rotationX: 90.0f));
        AssertNear(Vector3.UnitY, Direction(TRVersion.Game.TombEngine, FlameOfTombEngine, -1, 0.0f, rotationX: 90.0f));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 334u)]
    [DataRow(TRVersion.Game.TR4, WhiteSmokeOfTr4)]
    [DataRow(TRVersion.Game.TR5, WhiteSmokeOfTr5)]
    [DataRow(TRVersion.Game.TombEngine, WhiteSmokeOfTombEngine)]
    public void SmokeRisesFromThePlaceOfTheEmitter(TRVersion.Game game, uint slot)
    {
        Assert.AreEqual(new EmitterLook(WhiteSmoke, Vector3.Zero), Look(game, slot));
        Assert.AreEqual(new EmitterLook(BlackSmoke, Vector3.Zero), Look(game, slot + 1));
        Assert.AreEqual(new EmitterLook(Steam, Vector3.Zero), Look(game, slot + 2));
    }

    [TestMethod]
    public void TheOcbBlowsSteamOutOfAWall()
    {
        EmitterLook? steam = Look(TRVersion.Game.TR4, WhiteSmokeOfTr4 + 2, 8 + (45 << 4));
        AssertLook(Steam, 1.0f, new Vector3(0.0f, 0.0f, 320.0f), steam);
        AssertNear(-Vector3.UnitZ, steam!.Value.Jet!.Value.Direction);
        Assert.AreEqual(45, steam.Value.Jet.Value.LongestPause);

        AssertLook(Steam, 1.0f, new Vector3(0.0f, 0.0f, 256.0f), Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + 2, 8));
        Assert.IsNull(Look(TRVersion.Game.TR4, WhiteSmokeOfTr4, 8)!.Value.Jet, "Only steam has an OCB.");

        // Every smoke of Tomb Engine is a jet with an OCB, and a negative one only does no harm.
        EmitterLook? black = Look(TRVersion.Game.TombEngine, WhiteSmokeOfTombEngine + 1, -32);
        AssertLook(BlackSmoke, 1.0f, Vector3.Zero, black);
        Assert.AreEqual(2, black!.Value.Jet!.Value.LongestPause);
    }

    [TestMethod]
    [DataRow(-8)]
    [DataRow(-1)]
    [DataRow(-(45 << 4) + 8)]
    public void ANegativeOcbLeavesOnlyTheUsualSteam(int ocb)
    {
        // The jet would come after more than half an hour, but its place is moved at once.
        EmitterLook? steam = Look(TRVersion.Game.TR4, WhiteSmokeOfTr4 + 2, ocb, 90.0f);
        AssertLook(Steam, 1.0f, new Vector3(320.0f, 0.0f, 0.0f), steam);
        Assert.IsNull(steam!.Value.Jet);
        Assert.AreEqual(new EmitterLook(Steam, Vector3.Zero), Look(TRVersion.Game.TR4, WhiteSmokeOfTr4 + 2, -16, 90.0f), "Bit 3 is not set.");

        // In Tomb Raider V it is a jet of another kind.
        Assert.IsNull(Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + 2, ocb, 90.0f));
    }

    [TestMethod]
    [DataRow(0u, WhiteSmoke)]
    [DataRow(1u, BlackSmoke)]
    [DataRow(2u, Steam)]
    public void OneOcbOfTheFifthGameMovesTheSmokeAwayFromTheWallBehindIt(uint index, EmitterEffect effect)
    {
        AssertLook(effect, 1.0f, new Vector3(512.0f, 0.0f, 0.0f), Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + index, 111, 90.0f));
        AssertLook(effect, 1.0f, Vector3.Zero, Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + index, 111, 45.0f));
        Assert.IsNull(Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + index, 111)!.Value.Jet);
    }

    [TestMethod]
    [DataRow(12, true, DisplayName = "Without a pause, the bit is set anyway")]
    [DataRow(12 + (3 << 4), false, DisplayName = "The jet never starts, and nothing rises instead")]
    public void ABitOfTheOcbKeepsTheSteamOfTheFifthGameFromStarting(int ocb, bool shows)
    {
        Assert.AreEqual(shows, Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + 2, ocb)?.Jet?.IsSteady ?? false);
        Assert.AreEqual(shows, Look(TRVersion.Game.TR5, WhiteSmokeOfTr5 + 2, ocb) is not null);
        Assert.IsNotNull(Look(TRVersion.Game.TR4, WhiteSmokeOfTr4 + 2, ocb), "Tomb Raider IV has no such bit.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 336u, true)]
    [DataRow(TRVersion.Game.TR4, WhiteSmokeOfTr4, true)]
    [DataRow(TRVersion.Game.TR4, WhiteSmokeOfTr4 + 2, false)]
    [DataRow(TRVersion.Game.TombEngine, WhiteSmokeOfTombEngine, false)]
    public void SteamOfTheLaterGamesIsBubblesInTheWater(TRVersion.Game game, uint slot, bool shows)
    {
        MoveableInstance emitter = Place(game, slot, 0, 0.0f, 0.0f);
        emitter.Room.Properties.Type = RoomType.Water;

        Assert.AreEqual(shows, EmitterLook.Of(emitter) is not null);
    }

    [TestMethod]
    [DataRow(1, 256.0f, false)]
    [DataRow(4, 1024.0f, false)]
    [DataRow(9, 2304.0f, false)]
    [DataRow(10, 2560.0f, true)]
    [DataRow(42, 10752.0f, true)]
    [DataRow(0, 25.6f, false, DisplayName = "Without an OCB it is a thread")]
    [DataRow(-42, 25.6f, false, DisplayName = "A negative OCB is no width")]
    public void TheOcbIsTheWidthOfAWaterfallInClicks(int ocb, float width, bool hasLargeDrops)
    {
        EmitterLook? look = Look(TRVersion.Game.TombEngine, WaterfallOfTombEngine, ocb);

        AssertLook(EmitterEffect.Waterfall, 1.0f, new Vector3(0.0f, 64.0f, 0.0f), look);
        Assert.AreEqual((width, hasLargeDrops), (look!.Value.Waterfall!.Value.Width, look.Value.Waterfall.Value.HasLargeDrops));
        Assert.AreEqual(new Vector3(0.5f), look.Value.Color);
    }

    [TestMethod]
    public void AWaterfallGoesWhereItsObjectLooks()
    {
        EmitterWaterfall turned = Look(TRVersion.Game.TombEngine, WaterfallOfTombEngine, 4, 90.0f)!.Value.Waterfall!.Value;
        AssertNear(new Vector3(12.5f, 0.0f, 0.0f), turned.Velocity);
        AssertNear(-Vector3.UnitZ, turned.Across);

        // A tilt slows it down, and does not push it up or down.
        AssertNear(new Vector3(0.0f, 0.0f, 6.25f), Look(TRVersion.Game.TombEngine, WaterfallOfTombEngine, 4, 0.0f, 60.0f)!.Value.Waterfall!.Value.Velocity);
    }

    [TestMethod]
    [DataRow(0, Fireflies, 0)]
    [DataRow(8, Fireflies, 8)]
    [DataRow(100, Fireflies, 8)]
    [DataRow(-3, DarkFlies, 3)]
    [DataRow(short.MinValue, DarkFlies, 8)]
    public void TheOcbIsTheSpreadOfTheFlies(int ocb, EmitterEffect effect, int spread)
    {
        EmitterLook? look = Look(TRVersion.Game.TombEngine, FirefliesOfTombEngine, ocb);

        AssertLook(effect, 1.0f, new Vector3(0.0f, 200.0f, 0.0f), look);
        Assert.AreEqual(spread, look!.Value.Spread);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, WaterfallOfTombEngine, DisplayName = "The waterfall of Tomb Engine in TR4")]
    [DataRow(TRVersion.Game.TR4, 142u, DisplayName = "The flame itself")]
    [DataRow(TRVersion.Game.TR4, 247u, DisplayName = "A torch, which Lara has to light")]
    [DataRow(TRVersion.Game.TR3, FlameOfTr4, DisplayName = "The slot of TR4 in TR3")]
    [DataRow(TRVersion.Game.TR2, FlameOfTr3, DisplayName = "The slot of TR3 in TR2")]
    public void EveryOtherMoveableShowsNothing(TRVersion.Game game, uint slot)
        => Assert.IsNull(Look(game, slot));

    private static Vector3 Direction(TRVersion.Game game, uint slot, int ocb, float rotationY, float rotationX = 0.0f)
        => Look(game, slot, ocb, rotationY, rotationX)!.Value.Jet!.Value.Direction;

    private static EmitterLook? Look(TRVersion.Game game, uint slot, int ocb = 0, float rotationY = 0.0f, float rotationX = 0.0f)
        => EmitterLook.Of(Place(game, slot, ocb, rotationY, rotationX));

    private static MoveableInstance Place(TRVersion.Game game, uint slot, int ocb, float rotationY, float rotationX)
        => new LevelBuilder(game).AddRoom("Room", 5, 5).Add(new MoveableInstance
        {
            WadObjectId = new WadMoveableId(slot),
            Ocb = (short)ocb,
            RotationY = rotationY,
            RotationX = rotationX
        });

    private static void AssertLook(EmitterEffect effect, float size, Vector3 offset, EmitterLook? actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual((effect, size), (actual.Value.Effect, actual.Value.Size));
        AssertNear(offset, actual.Value.Offset);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.IsTrue(Vector3.Distance(expected, actual) < 0.01f, $"{expected} was expected, and it is {actual}.");
}
