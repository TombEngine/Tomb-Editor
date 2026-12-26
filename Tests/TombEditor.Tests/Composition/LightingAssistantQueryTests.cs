using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Lighting;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The queries of the lighting assistant (<c>lights.levels</c> and <c>lights.check</c>) through the real host: their texts, the sun light suggested for the flat hall of the fixture,
/// which <c>lights.set-room-sun</c> takes as it is and which gives the hall the depth it promised, the rooms that a check answers and leaves out, the refusals, and that neither query makes
/// an undo step or changes the lighting that the editor shows.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LightingAssistantQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(LightingAssistantCommandIds.Levels, CommandKind.Query, "LightingAssistant.Levels"),
        new(LightingAssistantCommandIds.Check, CommandKind.Query, "LightingAssistant.Check")
    ];

    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<LightingAssistantCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheHallLitByAPointLightIsFlat_AndTheSuggestedSunPlacedAsItIsGivesItTheDepthItPromised()
    {
        (RoomLightLevelsResult before, CommandRunResult placed, RoomLightLevelsResult after) = WithFixture(static workspace =>
        {
            RoomLightLevelsResult first = Run<RoomLightLevelsResult>(workspace, LightingAssistantCommandIds.Levels, "{\"room\": " + FixtureLevel.HallSlot + "}");
            SunSuggestionEntry suggestion = first.Summary.Suggestion ?? throw new AssertFailedException("The flat hall gets a sun light.");
            string arguments = JsonSerializer.Serialize(new { rooms = new[] { FixtureLevel.HallSlot }, settings = suggestion.Settings }, s_json);
            CommandRunResult run = HostRuns.Run(workspace, suggestion.Command, arguments, asAgent: true);

            return (first, run, Run<RoomLightLevelsResult>(workspace, LightingAssistantCommandIds.Levels, "{\"room\": " + FixtureLevel.HallSlot + "}"));
        });

        Assert.IsTrue(before.Summary.Problems.Contains(LightingProblem.Flat), "A point light lights every face of the hall alike.");
        Assert.AreEqual(0, before.Summary.Depth);
        Assert.AreEqual(LightsCommandIds.SetRoomSun, before.Summary.Suggestion!.Command);
        Assert.IsNull(before.Summary.Suggestion.Target);
        StringAssert.Contains(before.Summary.Advice, LightsCommandIds.SetRoomSun);
        CollectionAssert.AreEqual(new[] { "light", "depth" }, new[] { before.Light.Name, before.Depth.Name });

        Assert.AreEqual(CommandRunOutcome.Completed, placed.Outcome, placed.Message);
        Assert.IsFalse(after.Summary.Problems.Contains(LightingProblem.Flat), $"The sun gives the hall depth: {after.Summary.Depth}%.");
        Assert.AreEqual(before.Summary.Suggestion.ExpectedDepth, after.Summary.Depth, 1.0, "The hall has the depth that the suggestion promised, to the rounding of its settings.");
        Assert.AreNotEqual(before.Fingerprint, after.Fingerprint);
    }

    [TestMethod]
    public void TheCheckAnswersTheRoomsWithAProblem_OrEveryRoomWithAll_AndARoomMeantToBeDarkHasNone()
    {
        (int rooms, LightingCheckResult problems, LightingCheckResult darkAnnex, LightingCheckResult page) = WithFixture(static workspace => (
            workspace.Level.ExistingRooms.Count(),
            Run<LightingCheckResult>(workspace, LightingAssistantCommandIds.Check, "{}"),
            Run<LightingCheckResult>(workspace, LightingAssistantCommandIds.Check, "{\"darkRooms\": [" + FixtureLevel.AnnexSlot + "]}"),
            Run<LightingCheckResult>(workspace, LightingAssistantCommandIds.Check, "{\"all\": true, \"offset\": 1, \"limit\": 2}")));

        Assert.AreEqual(rooms, problems.Checked);
        Assert.IsTrue(problems.Rooms.All(static room => room.Problems.Count > 0), "Without all, only the rooms with a problem are answered.");
        Assert.IsTrue(problems.Rooms.Any(static room => room.Room == FixtureLevel.AnnexSlot), "The annex, lit by its ambient light alone, is flat.");

        RoomLightingEntry? annex = darkAnnex.Rooms.SingleOrDefault(static room => room.Room == FixtureLevel.AnnexSlot);

        Assert.IsNull(annex, "A room meant to be dark has no problem, so it is not answered.");
        Assert.AreEqual(problems.MeantToBeDark + 1, darkAnnex.MeantToBeDark);

        Assert.AreEqual(rooms, page.Total, "With all, every checked room is answered.");
        Assert.AreEqual(2, page.Rooms.Count);
        Assert.AreEqual(1, page.Offset);
        Assert.AreEqual(rooms - 3, page.Remaining);
        Assert.IsTrue(page.Rooms[0].Room < page.Rooms[1].Room, "The rooms are answered by slot.");
    }

    [TestMethod]
    public void TheQueriesRefuseARoomAnAreaAListAndAPageThatDoNotExist()
    {
        CommandRunOutcome[] outcomes = WithFixture(static workspace => new[]
        {
            HostRuns.Run(workspace, LightingAssistantCommandIds.Levels, "{\"room\": 99}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Levels, "{\"room\": 0, \"area\": {\"x0\": 8, \"z0\": 0, \"x1\": 12, \"z1\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Check, "{\"rooms\": []}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Check, "{\"rooms\": [99]}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Check, "{\"darkRooms\": [99]}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Check, "{\"limit\": 0}", asAgent: true).Outcome,
            HostRuns.Run(workspace, LightingAssistantCommandIds.Check, "{\"offset\": -1}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 7).ToArray(), outcomes);
    }

    [TestMethod]
    public void TheQueriesMakeNoUndoStep_AndLeaveTheLightingThatTheEditorShows()
    {
        (int steps, bool sameColors) = WithFixture(static workspace =>
        {
            RoomGeometry geometry = workspace.Level.Rooms[FixtureLevel.HallSlot]!.RoomGeometry;
            Vector3[] colors = [.. geometry.VertexColors];
            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            _ = Run<RoomLightLevelsResult>(workspace, LightingAssistantCommandIds.Levels, "{\"room\": 0}");
            _ = Run<LightingCheckResult>(workspace, LightingAssistantCommandIds.Check, "{\"all\": true}");

            return (workspace.Undo.Bridge.History.UndoDescriptions.Count - before, colors.SequenceEqual(geometry.VertexColors));
        });

        Assert.AreEqual(0, steps, "The lighting assistant only reads the level.");
        Assert.IsTrue(sameColors, "The estimate computes the baking apart and leaves the colors of the room alone.");
    }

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
