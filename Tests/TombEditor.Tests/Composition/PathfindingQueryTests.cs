using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The queries of the enemy pathfinding data (<c>pathfinding.summary</c>, <c>pathfinding.map</c>, <c>pathfinding.sector</c> and <c>pathfinding.reach</c>) through the real host,
/// on the fixture level (TombEngine): their English texts, the zones of the hall, the flip room, a reach that a raised wall of floor cuts once the level changes, a flyer
/// that the engine lets search every box, the refused arguments, and no step of the undo history.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PathfindingQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(PathfindingCommandIds.Summary, CommandKind.Query, "Pathfinding.Summary"),
        new(PathfindingCommandIds.Map, CommandKind.Query, "Pathfinding.Map"),
        new(PathfindingCommandIds.Sector, CommandKind.Query, "Pathfinding.Sector"),
        new(PathfindingCommandIds.Reach, CommandKind.Query, "Pathfinding.Reach")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<PathfindingCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheSummaryNamesTheKindsOfTombEngine_AndTheirRulesAndZones()
    {
        PathfindingSummaryResult summary = WithFixture(static workspace => Run<PathfindingSummaryResult>(workspace, PathfindingCommandIds.Summary, null));

        Assert.AreEqual(TRVersion.Game.TombEngine, summary.GameVersion);
        CollectionAssert.AreEqual(new[] { EnemyZone.Skeleton, EnemyZone.Basic, EnemyZone.Water, EnemyZone.Amphibious, EnemyZone.Human, EnemyZone.Flyer }, summary.Kinds.Select(static kind => kind.Kind).ToArray());
        Assert.IsTrue(summary.Boxes > 0);
        Assert.IsNull(summary.Lara, "The fixture has no Lara.");
        Assert.IsTrue(summary.Kinds.All(static kind => kind.ZoneCount > 0 && !string.IsNullOrEmpty(kind.Rule) && !string.IsNullOrEmpty(kind.Engine)));
    }

    [TestMethod]
    public void TheMapOfTheHallDrawsTheZonesOnTheGridOfTheTextMap()
    {
        (PathfindingMapResult map, RoomMapView plan) = WithFixture(static workspace => (
            Run<PathfindingMapResult>(workspace, PathfindingCommandIds.Map, "{\"room\": " + FixtureLevel.HallSlot + ", \"kinds\": [\"basic\", \"human\"]}"),
            RoomTextMap.Render(workspace.Level.Rooms[FixtureLevel.HallSlot]!, null, [RoomMapLayer.Plan])));

        Assert.AreEqual((FixtureLevel.HallSlot, false), (map.ReadRoom, map.Flipped));
        CollectionAssert.AreEqual(plan.Layers[0].Rows.ToArray(), map.Plan.Rows.ToArray(), "The plan is the one of rooms.map.");
        CollectionAssert.AreEqual(new[] { EnemyZone.Basic, EnemyZone.Human }, map.Layers.Select(static layer => layer.Kind).ToArray());

        PathfindingMapLayer basic = map.Layers[0];
        Assert.AreEqual("basicZones", basic.Grid.Name);
        Assert.AreEqual(plan.Layers[0].Rows[0], basic.Grid.Rows[0], "The columns are those of the text map.");

        // The hall is one floor around the wall at (2, 4), with the wall portal to the annex on its east border.
        PathfindingMapZone hall = basic.Zones.Single();
        Assert.AreEqual(8 * 8 - 1, hall.SectorCount);
        StringAssert.Contains(basic.Grid.Rows[1 + 9 - 4], "# A # A");
        Assert.IsTrue(basic.Grid.Rows[1 + 9 - 3].EndsWith(':'), "The wall portal is drawn as such.");
    }

    [TestMethod]
    public void AFlipRoomIsDrawnWithTheFlipMapsOn_AndRefusedWithThemOff()
    {
        (PathfindingMapResult flipRoom, PathfindingMapResult baseFlipped, CommandRunOutcome refused) = WithFixture(static workspace => (
            Run<PathfindingMapResult>(workspace, PathfindingCommandIds.Map, "{\"room\": " + FixtureLevel.FlippedSlot + ", \"kinds\": [\"basic\"]}"),
            Run<PathfindingMapResult>(workspace, PathfindingCommandIds.Map, "{\"room\": " + FixtureLevel.HallSlot + ", \"kinds\": [\"basic\"], \"flipped\": true}"),
            HostRuns.Run(workspace, PathfindingCommandIds.Map, "{\"room\": " + FixtureLevel.FlippedSlot + ", \"flipped\": false}", asAgent: true).Outcome));

        Assert.AreEqual((FixtureLevel.FlippedSlot, true), (flipRoom.ReadRoom, flipRoom.Flipped));
        Assert.AreEqual(FixtureLevel.FlippedSlot, baseFlipped.ReadRoom, "With the flip maps on the hall is read as its flip room.");
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused);
    }

    [TestMethod]
    public void TheSectorAnswersItsBoxZonesAndOverlaps_AndAWallHasNoBox()
    {
        (PathfindingSectorResult floor, PathfindingSectorResult wall) = WithFixture(static workspace => (
            Run<PathfindingSectorResult>(workspace, PathfindingCommandIds.Sector, "{\"room\": " + FixtureLevel.HallSlot + ", \"x\": 1, \"z\": 1}"),
            Run<PathfindingSectorResult>(workspace, PathfindingCommandIds.Sector, "{\"room\": " + FixtureLevel.HallSlot + ", \"x\": 2, \"z\": 4}")));

        Assert.IsNotNull(floor.Box);
        Assert.AreEqual(FixtureLevel.HallSlot, floor.Box.Room);
        Assert.AreEqual(6, floor.Zones.Count);
        Assert.IsTrue(floor.Overlaps.Count > 0);
        Assert.IsNull(wall.Box);
        Assert.AreEqual(0, wall.Zones.Count);
    }

    [TestMethod]
    public void AReachAcrossTheHallFailsOnceARaisedWallOfFloorCutsIt_BecauseTheDataFollowsTheLevel()
    {
        (PathfindingReachResult before, PathfindingReachResult after, PathfindingReachResult island) = WithFixture(static workspace =>
        {
            const string Across = "{\"kind\": \"basic\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 0, \"x\": 8, \"z\": 8}}";
            PathfindingReachResult first = Run<PathfindingReachResult>(workspace, PathfindingCommandIds.Reach, Across);
            Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;

            // A row of floor four clicks high from wall to wall at z 5: basic enemies climb one click.
            for (int x = 1; x <= 8; x++)
            {
                Sector sector = hall.Sectors[x, 5];
                sector.Floor.XnZn = sector.Floor.XnZp = sector.Floor.XpZn = sector.Floor.XpZp = 1024;
            }

            PathfindingReachResult second = Run<PathfindingReachResult>(workspace, PathfindingCommandIds.Reach, Across);
            PathfindingReachResult toIsland = Run<PathfindingReachResult>(workspace, PathfindingCommandIds.Reach,
                "{\"kind\": \"human\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": " + FixtureLevel.IslandSlot + ", \"x\": 2, \"z\": 2}}");

            return (first, second, toIsland);
        });

        Assert.IsTrue(before.Reachable, before.Message);
        Assert.AreEqual(EnemyReachOutcome.Reachable, before.Outcome);
        Assert.IsTrue(before.Path.Count > 0);
        Assert.AreEqual(before.From.Zone, before.To.Zone);

        Assert.IsFalse(after.Reachable, "The raised row splits the zone of the basic enemies.");
        Assert.AreEqual(EnemyReachOutcome.OtherZone, after.Outcome);
        Assert.AreNotEqual(before.Fingerprint, after.Fingerprint);

        Assert.AreEqual(EnemyReachOutcome.OtherZone, island.Outcome, "The island is joined to no room.");
    }

    [TestMethod]
    public void AFlyerReachesTheWaterRoomAboveTheHall_BecauseTheEngineIgnoresTheZoneOfFlyers()
    {
        PathfindingReachResult flyer = WithFixture(static workspace => Run<PathfindingReachResult>(workspace, PathfindingCommandIds.Reach,
            "{\"kind\": \"flyer\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": " + FixtureLevel.UpperSlot + ", \"x\": 2, \"z\": 2}}"));

        Assert.AreEqual(EnemySearch.EveryBox, flyer.Search);
        Assert.AreNotEqual(flyer.From.Zone, flyer.To.Zone, "The flyer zone keeps the dry hall and the water room apart.");
        Assert.IsTrue(flyer.Reachable, flyer.Message);
        Assert.IsNull(flyer.PathKeepsToZoneRule);
        StringAssert.Contains(flyer.Message, "searches every box");
    }

    [TestMethod]
    public void TheQueriesRefuseArgumentsThatDoNotFit()
    {
        CommandRunOutcome[] outcomes = WithFixture(static workspace => new[]
        {
            HostRuns.Run(workspace, PathfindingCommandIds.Summary, "{\"kinds\": [\"crocodile\"]}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Summary, "{\"kinds\": []}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Map, "{\"room\": 99}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Map, "{\"room\": 0, \"area\": {\"x0\": 8, \"z0\": 0, \"x1\": 12, \"z1\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Sector, "{\"room\": 0, \"x\": 10, \"z\": 1}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Reach, "{\"kind\": \"basic\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Reach, "{\"kind\": \"crocodile\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 0, \"x\": 2, \"z\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, PathfindingCommandIds.Reach, "{\"kind\": \"basic\", \"from\": {\"room\": 3, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 0, \"x\": 2, \"z\": 2}}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 8).ToArray(), outcomes);
    }

    [TestMethod]
    public void TheQueriesMakeNoStepOfTheUndoHistory()
    {
        int steps = WithFixture(static workspace =>
        {
            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            _ = Run<PathfindingSummaryResult>(workspace, PathfindingCommandIds.Summary, null);
            _ = Run<PathfindingMapResult>(workspace, PathfindingCommandIds.Map, "{\"room\": 0}");
            _ = Run<PathfindingSectorResult>(workspace, PathfindingCommandIds.Sector, "{\"room\": 0, \"x\": 1, \"z\": 1}");
            _ = Run<PathfindingReachResult>(workspace, PathfindingCommandIds.Reach, "{\"kind\": \"flyer\", \"from\": {\"room\": 0, \"x\": 1, \"z\": 1}, \"to\": {\"room\": 0, \"x\": 3, \"z\": 3}}");

            return workspace.Undo.Bridge.History.UndoDescriptions.Count - before;
        });

        Assert.AreEqual(0, steps, "The queries only read the level.");
    }

    private static T Run<T>(Workspace workspace, string id, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, id, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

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
