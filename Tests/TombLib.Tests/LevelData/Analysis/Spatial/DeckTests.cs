using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// A bridge or a trapdoor is a second floor in a sector: Lara stands on it, walks under it where there is room, and does not get through it until it is open.
/// </summary>
[TestClass]
public class DeckTests
{
    private const int Row = SpatialLevels.Row;

    [TestMethod]
    public void ABridgeOverAPitIsWalked_AndTheFloorBelowItIsAPlaceOfItsOwn()
    {
        (MovementRules rules, Room corridor) = Pit(depth: -2048);
        var below = new RoomCell(corridor, 3, Row);
        RoomCell bridge = rules.Space.Lay(below, new Deck(0.0f))!.Value;

        IReadOnlyList<Move> moves = rules.MovesToward(new RoomCell(corridor, 2, Row), Direction.PositiveX);

        CollectionAssert.AreEquivalent(new[] { (below, MoveKind.TooLow), (bridge, MoveKind.Walk) }, moves.Select(static move => (move.To!.Value, move.Kind)).ToArray());
        Assert.AreNotEqual(below, bridge);
        Assert.AreEqual(0.0f, bridge.FloorAt(0.5f, 0.5f));
        Assert.AreEqual(1792.0f, rules.Clearance(below), "The underside of the bridge is one click below its top.");
        Assert.AreEqual(MoveKind.Walk, rules.BestToward(bridge, Direction.NegativeX).Kind);
        Assert.AreEqual(MoveKind.Drop, rules.MovesToward(bridge, Direction.PositiveX).Single().Kind, "Past the bridge the pit goes on.");
        Assert.AreEqual(MoveKind.Walk, rules.MovesToward(new RoomCell(corridor, 4, Row), Direction.NegativeX).Single(move => move.To == below).Kind);
    }

    [TestMethod]
    [DataRow(1792, MoveKind.Climb)]
    [DataRow(2048, MoveKind.TooHigh)]
    public void ABridgeOverheadIsClimbedFromTheSectorBesideIt(int height, MoveKind expected)
    {
        (MovementRules rules, Room corridor) = Pit(depth: 0);
        RoomCell bridge = rules.Space.Lay(new RoomCell(corridor, 3, Row), new Deck(height))!.Value;

        Assert.AreEqual(expected, rules.MovesToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Single(move => move.To == bridge).Kind);
    }

    [TestMethod]
    public void ADeckThatLaraGetsThroughIsNoCeiling_AndOneThatSheCannotStandOnIsNoFloor()
    {
        (MovementRules rules, Room corridor) = Pit(depth: -2048);
        var below = new RoomCell(corridor, 3, Row);
        var deck = new Deck(0.0f);
        RoomCell top = rules.Space.Lay(below, deck)!.Value;

        deck.CanPass = true;
        Assert.AreEqual(MoveKind.Drop, rules.MovesToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Single(move => move.To == below).Kind);

        deck.CanStand = false;
        Assert.IsFalse(rules.MovesToward(new RoomCell(corridor, 2, Row), Direction.PositiveX).Any(move => move.To == top));
    }

    [TestMethod]
    public void ATiltedBridgeIsHighOnOneSide()
    {
        var deck = new Deck(1000.0f, new Vector2(256.0f, 0.0f));
        var falling = new Deck(1000.0f, new Vector2(0.0f, -512.0f));

        Assert.AreEqual((1000.0f, 1256.0f), (deck.TopAt(0.0f, 0.5f), deck.TopAt(1.0f, 0.5f)));
        Assert.AreEqual((1512.0f, 1000.0f), (falling.TopAt(0.5f, 0.0f), falling.TopAt(0.5f, 1.0f)));
        Assert.IsFalse(falling.IsSteep);
        Assert.IsTrue(new Deck(0.0f, new Vector2(768.0f, 0.0f)).IsSteep);
    }

    [TestMethod]
    public void ABridgeIsJumpedToAndFrom_AndStopsAFlightThroughIt()
    {
        // A take-off at sector 2, a deep pit after it, and a bridge three sectors away.
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(3, Row, 9, Row), -8192));
        var takeOff = new RoomCell(corridor, 2, Row);
        RoomCell bridge = rules.Space.Lay(new RoomCell(corridor, 5, Row), new Deck(0.0f))!.Value;

        JumpResult onto = JumpReach.Judge(rules, takeOff, bridge.WorldSector);
        Assert.AreEqual((bridge, JumpOutcome.Lands), (onto.Target!.Value, onto.Outcome));
        Assert.AreEqual(JumpOutcome.Lands, JumpReach.Judge(rules, bridge, takeOff.WorldSector).Outcome);
        Assert.IsTrue(new RouteFinder(rules).JumpsFrom(takeOff, static _ => true).Any(step => step.Move.To == bridge));

        RoomCell wall = rules.Space.Lay(new RoomCell(corridor, 4, Row), new Deck(100.0f))!.Value;
        JumpResult stopped = JumpReach.Judge(rules, takeOff, bridge.WorldSector);
        Assert.AreEqual((JumpObstacle.Obstacle, wall.X), (stopped.Obstacle, stopped.BlockedAt!.Value.X), "The bridge between lies in the height of the take-off.");
    }

    [TestMethod]
    public void AFloorUnderABridgeIsNotJumpedToFromAboveTheBridge()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(3, Row, 4, Row), -8192).Floor(new RectangleInt2(5, Row, 9, Row), -1024));
        var takeOff = new RoomCell(corridor, 2, Row);
        var below = new RoomCell(corridor, 5, Row);

        Assert.AreEqual(below, JumpReach.Judge(rules, takeOff, below.WorldSector).Target);
        rules.Space.Lay(below, new Deck(0.0f));
        Assert.IsFalse(JumpReach.JudgeEach(rules, takeOff, below.WorldSector).Any(jump => jump.Target == below));
    }

    [TestMethod]
    public void ADeckInsideAFloorOrInWaterIsNone()
    {
        (MovementRules rules, Room corridor) = Pit(depth: 512);
        Assert.IsNull(rules.Space.Lay(new RoomCell(corridor, 3, Row), new Deck(256.0f)));

        (MovementRules pool, _, Room water) = SpatialLevels.BankAndPool();
        Assert.IsNull(pool.Space.Lay(new RoomCell(water, 2, Row), new Deck(-1024.0f)));
        Assert.AreEqual(0, pool.Space.Decks.Count());
    }

    // A corridor whose sectors 3 to 10 lie lower or higher than the first two.
    private static (MovementRules Rules, Room Corridor) Pit(int depth)
        => SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(3, Row, 10, Row), depth));
}
