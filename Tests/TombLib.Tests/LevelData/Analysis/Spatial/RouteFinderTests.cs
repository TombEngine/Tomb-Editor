using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// A route between two sectors uses the moves Lara can make, through portals, across gaps she can jump and through water, and says how close it got when
/// there is none.
/// </summary>
[TestClass]
public class RouteFinderTests
{
    private const int Row = SpatialLevels.Row;

    [TestMethod]
    public void ARouteGoesThroughAWallPortal_AndClimbsTheLedgeOnTheWay()
    {
        (MovementRules rules, Room west, Room east) = SpatialLevels.TwoRooms(room => room.Floor(new RectangleInt2(4, 1, 6, 3), 512));

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(west, 1, 1), new RoomCell(east, 6, 3));

        Assert.IsTrue(route.Found);
        Assert.AreEqual(new RoomCell(east, 6, 3), route.Steps[^1].Move.To);
        Assert.AreEqual(1, route.Steps.Count(step => step.Move.Kind == MoveKind.Climb));
        Assert.IsTrue(route.Steps.All(step => step.Move.Kind is MoveKind.Walk or MoveKind.Climb));
    }

    [TestMethod]
    public void ADeepPitOfTwoSectorsIsJumped()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(4, Row, 5, Row), -2048));

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(corridor, 1, Row), new RoomCell(corridor, 10, Row));

        Assert.IsTrue(route.Found);
        RouteStep jump = route.Steps.Single(step => step.Move.Kind == MoveKind.Jump);
        Assert.AreEqual(JumpOutcome.Lands, jump.Jump?.Outcome);
        Assert.AreEqual(new RoomCell(corridor, 3, Row), jump.Move.From);
        Assert.AreEqual(new RoomCell(corridor, 6, Row), jump.Move.To);
    }

    [TestMethod]
    public void APitTooWideToJumpAndTooDeepToClimbOutOf_HasNoRoute_AndTheAnswerSaysHowCloseItGot()
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room => room.Floor(new RectangleInt2(4, Row, 7, Row), -2048));

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(corridor, 1, Row), new RoomCell(corridor, 10, Row));

        Assert.IsFalse(route.Found);
        Assert.IsFalse(route.Exhausted);
        Assert.AreEqual(0, route.Steps.Count);
        Assert.AreEqual(new RoomCell(corridor, 7, Row), route.Closest, "Lara can drop into the pit and walk to its far wall.");
    }

    [TestMethod]
    public void AJumpGoesInAnyDirection()
    {
        // Two towers in a hall, two sectors away from each other on one axis and one on the other.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 8).Floor(new RectangleInt2(1, 1, 6, 6), -4096).Floor(new RectangleInt2(2, 2, 2, 2), 0).Floor(new RectangleInt2(4, 3, 4, 3), 0);
        var rules = new MovementRules(new LevelSpace(builder.Build()), MovementProfile.Default);

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(hall.Room, 2, 2), new RoomCell(hall.Room, 4, 3));

        Assert.IsTrue(route.Found);
        Assert.AreEqual(JumpOutcome.Lands, route.Steps.Single().Jump?.Outcome);
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void ASlopeInFrontOfTheFarSideTakesTheGrabAway(bool withSlope, bool expected)
    {
        (MovementRules rules, Room corridor) = SpatialLevels.Corridor(room =>
        {
            room.Floor(new RectangleInt2(4, Row, 6, Row), -2048);

            if (withSlope)
                room.FloorSlope(new RectangleInt2(6, Row, 6, Row), Direction.PositiveX, 1024, -1024);
        });

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(corridor, 1, Row), new RoomCell(corridor, 10, Row));

        Assert.AreEqual(expected, route.Found);
    }

    [TestMethod]
    public void APoolTooWideToJumpAcrossIsCrossedThroughTheWater()
    {
        (MovementRules rules, Room bank, Room pool) = SpatialLevels.BankAndPool(poolWidth: 5);

        RouteResult route = new RouteFinder(rules).Find(new RoomCell(bank, 1, Row), new RoomCell(bank, 10, Row));

        Assert.IsTrue(route.Found);
        Assert.IsTrue(route.Steps.Any(step => step.Move.To?.Room == pool), "Lara goes into the pool, by walking in or by jumping in.");
        Assert.AreEqual(1, route.Steps.Count(step => step.Move.Kind == MoveKind.LeaveWater));
        Assert.AreEqual(new RoomCell(bank, 10, Row), route.Steps[^1].Move.To);
    }
}
