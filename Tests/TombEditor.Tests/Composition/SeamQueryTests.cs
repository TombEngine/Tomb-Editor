using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Text.Json;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.Seams;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Seams;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The query that checks the room geometry for T-junctions (<c>seams.list</c>) through the real host: its English text, the findings of a raised floor beside the walls of
/// the fixture hall with their slots and fix, the pages and the area filter, the refusal of arguments out of range, and no step of the undo history.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SeamQueryTests
{
    private static readonly GroupCommandRow[] s_rows = [new(SeamCommandIds.List, CommandKind.Query, "Seams.List")];

    [TestMethod]
    public void TheCoreOfTheGroupIsAQueryWithItsEnglishText_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<SeamCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void ARaisedFloorBesideTheWallsOfTheHallIsReported_WithItsFixAndTheCountOfTheRoom_AndThePagesFollowEachOther()
    {
        (SeamFinding[] expected, SeamListResult whole, SeamListResult first, SeamListResult second) = WithFixture(static workspace =>
        {
            Room hall = RaiseCorner(workspace);

            return (
                SeamCheck.Check(hall).ToArray(),
                Run(workspace, "{\"room\": " + FixtureLevel.HallSlot + "}"),
                Run(workspace, "{\"room\": " + FixtureLevel.HallSlot + ", \"limit\": 1}"),
                Run(workspace, "{\"room\": " + FixtureLevel.HallSlot + ", \"limit\": 1, \"offset\": 1}"));
        });

        // The border wall west of the sector (1, 2) runs from the floor to the ceiling past the corner where the step of the raised sector (1, 1) ends at four clicks.
        SeamEntry beside = whole.Findings.Single(static entry => (entry.X, entry.Z) == (0, 2) && entry.Heights.SequenceEqual([1024]));

        Assert.AreEqual(expected.Length, whole.Total);
        Assert.AreEqual(expected.Length, whole.Rooms.Single().Count);
        CollectionAssert.AreEqual(expected.Take(whole.Findings.Count).Select(static finding => (finding.Sector.X, finding.Sector.Y, finding.Face)).ToArray(),
            whole.Findings.Select(static entry => (entry.X, entry.Z, entry.Face)).ToArray(), "The page lists the findings of the check in their order.");
        Assert.AreEqual(FixtureLevel.HallSlot, beside.Room);
        Assert.IsTrue(beside.Meeting.Any(static face => (face.Room, face.X, face.Z) == (FixtureLevel.HallSlot, 1, 1)), "The step of the raised sector meets the edge.");
        Assert.IsFalse(string.IsNullOrEmpty(beside.SuggestedFix));

        Assert.AreEqual((1, expected.Length - 1), (first.Findings.Count, first.Remaining));
        Assert.AreEqual((whole.Findings[1].X, whole.Findings[1].Z, whole.Findings[1].Face), (second.Findings[0].X, second.Findings[0].Z, second.Findings[0].Face), "The second page starts where the first ended.");
        Assert.AreNotEqual(first.Fingerprint, second.Fingerprint);
    }

    [TestMethod]
    public void AWholeLevelListsTheCountsOfAtMostOneHundredRooms_AndSaysHowManyRoomsWithFindingsAreLeft()
    {
        (int roomsWithFindings, SeamListResult result) = WithFixture(static workspace =>
        {
            for (int i = 0; i <= SeamServices.MaxListedRooms; i++)
                AddRaisedCorridor(workspace.Level, i);

            return (SeamCheck.Check(workspace.Level).Select(static finding => finding.Room).Distinct().Count(), Run(workspace, "{\"limit\": 1}"));
        });

        Assert.IsTrue(roomsWithFindings > SeamServices.MaxListedRooms, "Every added corridor has findings.");
        Assert.AreEqual(SeamServices.MaxListedRooms, result.Rooms.Count);
        Assert.AreEqual(roomsWithFindings - SeamServices.MaxListedRooms, result.RoomsLeft, "The answer says how many rooms with findings it does not list.");
    }

    [TestMethod]
    public void AnAreaKeepsTheFindingsOfItsSectors()
    {
        SeamListResult result = WithFixture(static workspace =>
        {
            RaiseCorner(workspace);

            return Run(workspace, "{\"room\": " + FixtureLevel.HallSlot + ", \"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 0, \"z1\": 9}}");
        });

        Assert.IsTrue(result.Findings.Count > 0);
        Assert.IsTrue(result.Findings.All(static entry => entry.X == 0), "Only the faces of the sectors of the area are reported.");
    }

    [TestMethod]
    public void TheQueryRefusesARoomAnAreaAPageAndAnAreaWithoutARoomThatDoNotFit()
    {
        CommandRunOutcome[] outcomes = WithFixture(static workspace => new[]
        {
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"room\": 99}", asAgent: true).Outcome,
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"room\": 0, \"area\": {\"x0\": 8, \"z0\": 0, \"x1\": 12, \"z1\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"area\": {\"x0\": 0, \"z0\": 0, \"x1\": 1, \"z1\": 1}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"limit\": 0}", asAgent: true).Outcome,
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"limit\": 201}", asAgent: true).Outcome,
            HostRuns.Run(workspace, SeamCommandIds.List, "{\"offset\": -1}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 6).ToArray(), outcomes);
    }

    [TestMethod]
    [DataRow(SeamCommandIds.List, "findings")]
    [DataRow(TexturingAssistantCommandIds.Check, "rooms")]
    [DataRow(LevelBuildCommandIds.Check, "findings")]
    public void EachCheckOfRoomsTakesOneRoomOrAListOfRooms(string id, string expected)
    {
        (string one, string list, string both, CommandRunOutcome[] refused) = WithFixture(editor =>
        {
            RaiseCorner(editor);
            FaceTextures.Fill(editor.Level);

            return (Answer("{\"room\": 0}"), Answer("{\"rooms\": [0]}"), Answer("{\"rooms\": [0, " + FixtureLevel.FlippedSlot + "]}"),
                new[] { Outcome("{\"room\": 0, \"rooms\": [0]}"), Outcome("{\"rooms\": []}"), Outcome("{\"rooms\": [99]}") });

            string Answer(string arguments)
            {
                CommandRunResult run = HostRuns.Run(editor, id, arguments, asAgent: true);

                Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
                return run.ReadValue<JsonElement>().GetRawText();
            }

            CommandRunOutcome Outcome(string arguments)
                => HostRuns.Run(editor, id, arguments, asAgent: true).Outcome;
        });

        StringAssert.Contains(one, "\"" + expected + "\"");
        Assert.AreEqual(one, list);
        Assert.AreNotEqual(one, both);
        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 3).ToArray(), refused);
    }

    [TestMethod]
    public void TheQueryMakesNoStepOfTheUndoHistory()
    {
        int steps = WithFixture(static workspace =>
        {
            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            _ = Run(workspace, null);

            return workspace.Undo.Bridge.History.UndoDescriptions.Count - before;
        });

        Assert.AreEqual(0, steps, "The check only reads the geometry.");
    }

    // Raises the floor of the sector (1, 1) of the hall by four clicks, beside its border walls on the west and the south, and rebuilds the geometry.
    private static Room RaiseCorner(Workspace workspace)
    {
        Room hall = workspace.Level.Rooms[FixtureLevel.HallSlot]!;
        Sector sector = hall.Sectors[1, 1];

        sector.Floor.XnZn = sector.Floor.XnZp = sector.Floor.XpZn = sector.Floor.XpZp = sector.Floor.Max + 1024;
        hall.BuildGeometry();

        return hall;
    }

    // Adds a corridor of 5 by 3 sectors in a free slot, away from the other rooms, with its middle sector raised by two clicks beside the border walls.
    private static void AddRaisedCorridor(Level level, int index)
    {
        var corridor = new Room(level, 5, 3, level.Settings.DefaultAmbientLight, "Corridor " + index) { Position = new(20 + 6 * index, 0, 20) };
        Sector sector = corridor.Sectors[2, 1];

        sector.Floor.XnZn = sector.Floor.XnZp = sector.Floor.XpZn = sector.Floor.XpZp = 512;
        level.AssignRoomToFree(corridor);
        corridor.BuildGeometry();
    }

    private static SeamListResult Run(Workspace workspace, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(workspace, SeamCommandIds.List, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<SeamListResult>()!;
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
