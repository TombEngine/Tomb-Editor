using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Spatial;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The queries of the Space group (<c>space.at</c>, <c>space.sector</c>, <c>space.connection</c>, <c>space.route</c>, <c>space.jump</c> and <c>space.line-of-sight</c>) on the fixture level:
/// the rooms and sectors they answer by slot, the refusal of flip rooms and walls, and the portals they give with the addresses of <c>portals.list</c>. The rules themselves are tested in
/// <c>TombLib.Tests</c>.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SpatialQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(SpatialCommandIds.At, CommandKind.Query, "Spatial.At"),
        new(SpatialCommandIds.Sector, CommandKind.Query, "Spatial.Sector"),
        new(SpatialCommandIds.Connection, CommandKind.Query, "Spatial.Connection"),
        new(SpatialCommandIds.Route, CommandKind.Query, "Spatial.Route"),
        new(SpatialCommandIds.Jump, CommandKind.Query, "Spatial.Jump"),
        new(SpatialCommandIds.LineOfSight, CommandKind.Query, "Spatial.LineOfSight")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<SpatialCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void ASectorIsReadWithItsMovesAndLimits_AndAWallIsRefused()
    {
        (SectorAnswer open, SectorAnswer flipped, CommandRunResult wall) = WithFixture(static workspace => (
            Run<SectorAnswer>(workspace, SpatialCommandIds.Sector, Sector(FixtureLevel.HallSlot, 1, 1)),
            Run<SectorAnswer>(workspace, SpatialCommandIds.Sector, Sector(FixtureLevel.FlippedSlot, 1, 1)),
            HostRuns.Run(workspace, SpatialCommandIds.Sector, Sector(FixtureLevel.HallSlot, 2, 4), asAgent: true)));

        Assert.AreEqual(new PlaceInfo(FixtureLevel.HallSlot, 1, 1, 0, false), open.Place);
        Assert.AreEqual(Stance.Stands, open.Stance);
        Assert.AreEqual(4, open.Moves.Count(static move => move.Side != Side.Vertical), "One move for each of the four sides.");
        Assert.AreEqual(MoveKind.Wall, open.Moves.Single(static move => move.Side == Side.West).Kind, "West of (1, 1) is the border wall.");
        Assert.AreEqual(762, open.Limits.Headroom);
        Assert.IsNotNull(open.Limits.CrawlHeight, "TombEngine has crawling.");
        Assert.AreEqual(FixtureLevel.FlippedSlot, flipped.Place.Room, "A flip room is read with its flip map on.");
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, wall.Outcome);
    }

    [TestMethod]
    public void TheHallAndTheAnnexConnectThroughTheirWallPortal_AndARouteWalksThroughIt_AndAFlipRoomIsRefused()
    {
        (ConnectionAnswer connection, ConnectionAnswer island, CommandRunResult flipped, RouteAnswer route) = WithFixture(static workspace => (
            Run<ConnectionAnswer>(workspace, SpatialCommandIds.Connection, "{\"from\": " + FixtureLevel.HallSlot + ", \"to\": " + FixtureLevel.AnnexSlot + "}"),
            Run<ConnectionAnswer>(workspace, SpatialCommandIds.Connection, "{\"from\": " + FixtureLevel.HallSlot + ", \"to\": " + FixtureLevel.IslandSlot + "}"),
            HostRuns.Run(workspace, SpatialCommandIds.Connection, "{\"from\": " + FixtureLevel.HallSlot + ", \"to\": " + FixtureLevel.FlippedSlot + "}", asAgent: true),
            Run<RouteAnswer>(workspace, SpatialCommandIds.Route, "{\"from\": " + Sector(FixtureLevel.HallSlot, 1, 1) + ", \"to\": " + Sector(FixtureLevel.AnnexSlot, 5, 5) + "}")));

        Assert.IsTrue(connection.Connected);
        Assert.AreEqual(2, connection.Direct.Count, "The portal is listed from both sides.");
        Assert.AreEqual(FixtureLevel.AnnexSlot, connection.Route?.Single().To);
        Assert.AreEqual(FixtureLevel.AnnexSlot, connection.Route?.Single().Portals.Single().Portal.Destination);
        Assert.IsFalse(island.Connected);
        Assert.IsNull(island.SolidRoute);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, flipped.Outcome);
        StringAssert.Contains(flipped.Message, "flip room");

        Assert.IsTrue(route.Found);
        Assert.AreEqual(new PlaceInfo(FixtureLevel.AnnexSlot, 5, 5, 0, false), route.To);
        Assert.AreEqual(route.To, route.Legs[^1].To);
        Assert.AreEqual(route.Steps, route.Legs.Sum(static leg => leg.Steps));
        Assert.IsTrue(route.Legs.Any(static leg => leg.To.Room == FixtureLevel.AnnexSlot));
    }

    [TestMethod]
    public void APointUnderTheCeilingPortalIsInTheWaterRoomAbove_AndALineIntoTheAnnexIsClear()
    {
        (PointAnswer water, SightAnswer sight, JumpAnswer jump) = WithFixture(static workspace => (
            Run<PointAnswer>(workspace, SpatialCommandIds.At, "{\"x\": 4608, \"y\": 3500, \"z\": 6656}"),
            Run<SightAnswer>(workspace, SpatialCommandIds.LineOfSight, "{\"from\": {\"x\": 1536, \"y\": 1000, \"z\": 3584}, \"to\": {\"x\": 12000, \"y\": 1000, \"z\": 3584}}"),
            Run<JumpAnswer>(workspace, SpatialCommandIds.Jump, "{\"from\": " + Sector(FixtureLevel.HallSlot, 1, 7) + ", \"to\": " + Sector(FixtureLevel.HallSlot, 1, 5) + "}")));

        Assert.AreEqual(PointPlace.Open, water.Place);
        Assert.AreEqual(FixtureLevel.UpperSlot, water.Sector?.Room);
        Assert.IsTrue(water.Sector?.Water);
        Assert.AreEqual(FixtureLevel.HallSlot, water.Floor?.Room, "The water room has a floor portal down into the hall.");
        Assert.AreEqual(2, water.Column.Count);

        Assert.IsTrue(sight.Clear, sight.Block.ToString());
        CollectionAssert.AreEqual(new[] { FixtureLevel.HallSlot, FixtureLevel.AnnexSlot }, sight.Rooms.ToArray());

        Assert.AreEqual(JumpOutcome.Lands, jump.Outcome);
        Assert.AreEqual(1.0f, jump.Gap);
        StringAssert.Contains(jump.Basis, "rules of thumb");
    }

    [TestMethod]
    public void AJumpInAFlipRoomIsJudged_AndAJumpThatOnlyTheLimitsRefuseSaysSo()
    {
        (JumpAnswer flipped, JumpAnswer high) = WithFixture(static workspace =>
        {
            TombLib.LevelData.Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
            JumpAnswer inFlipRoom = Run<JumpAnswer>(workspace, SpatialCommandIds.Jump, "{\"from\": " + Sector(FixtureLevel.FlippedSlot, 1, 1) + ", \"to\": " + Sector(FixtureLevel.FlippedSlot, 1, 2) + "}");

            hall.Sectors[1, 5].Floor.SetHeight(hall.Sectors[1, 7].Floor.Max + 768);

            return (inFlipRoom, Run<JumpAnswer>(workspace, SpatialCommandIds.Jump, "{\"from\": " + Sector(FixtureLevel.HallSlot, 1, 7) + ", \"to\": " + Sector(FixtureLevel.HallSlot, 1, 5) + "}"));
        });

        Assert.AreEqual(FixtureLevel.FlippedSlot, flipped.To.Room);
        Assert.IsNull(flipped.AtMost);
        Assert.AreEqual(JumpObstacle.TooHigh, high.Obstacle);
        Assert.IsTrue(high.AtMost, "The animations get her up there, the limits of the level do not.");
    }

    [TestMethod]
    public void AJumpOntoASteepSlopeSaysThatSheSlides()
    {
        (JumpAnswer flat, JumpAnswer steep) = WithFixture(static editor =>
        {
            const string Hall = "{\"from\": {0}, \"to\": {1}}";
            string arguments = Hall.Replace("{0}", Sector(FixtureLevel.HallSlot, 1, 7)).Replace("{1}", Sector(FixtureLevel.HallSlot, 1, 5));
            ref SectorSurface floor = ref editor.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[1, 5].Floor;
            JumpAnswer before = Run<JumpAnswer>(editor, SpatialCommandIds.Jump, arguments);

            floor.XnZp -= 1024;
            floor.XpZp -= 1024;

            return (before, Run<JumpAnswer>(editor, SpatialCommandIds.Jump, arguments));
        });

        Assert.IsFalse(flat.Slides);
        Assert.AreEqual(0, flat.Notes.Count);
        Assert.AreEqual(JumpOutcome.Lands, steep.Outcome);
        Assert.IsTrue(steep.Slides);
        StringAssert.Contains(steep.Notes.Single(), "slides");
    }

    private static string Sector(int room, int x, int z)
        => "{\"room\": " + room + ", \"x\": " + x + ", \"z\": " + z + "}";

    private static T Run<T>(Workspace workspace, string id, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

        return run.ReadValue<T>()!;
    }

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
