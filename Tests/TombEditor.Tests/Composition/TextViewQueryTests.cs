using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Commands.TextViews;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The queries that draw a room as text (<c>rooms.map</c> and <c>rooms.section</c>) through the real host: their texts, the portal letters and object addresses of a map of the
/// fixture hall (an address that <c>objects.get</c> takes), the refusal of a room, an area or a cut that does not exist, and the fingerprint that follows a change of the room.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TextViewQueryTests
{
    private static readonly GroupCommandRow[] s_rows =
    [
        new(TextViewCommandIds.Map, CommandKind.Query, "TextViews.Map"),
        new(TextViewCommandIds.Section, CommandKind.Query, "TextViews.Section")
    ];

    [TestMethod]
    public void TheCoresOfTheGroupAreQueriesWithTheirEnglishTexts_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<TextViewCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheMapOfTheHallMarksThePortalToTheAnnexInItsEastWall_AndListsObjectsByAnAddressThatObjectsGetTakes()
    {
        (RoomMapResult map, ObjectDetailsResult first) = WithFixture(static workspace =>
        {
            RoomMapResult result = Run<RoomMapResult>(workspace, TextViewCommandIds.Map, "{\"room\": " + FixtureLevel.HallSlot + "}");
            MapObjectEntry entry = result.Objects[0];
            string address = "{\"target\": {\"room\": " + FixtureLevel.HallSlot + ", \"index\": " + entry.Index + ", \"fingerprint\": \"" + result.ObjectListFingerprint + "\"}}";

            return (result, Run<ObjectDetailsResult>(workspace, ObjectsCommandIds.Get, address));
        });

        Assert.AreEqual((10, 10), (map.SizeX, map.SizeZ));
        Assert.IsNull(map.Cut);
        CollectionAssert.AreEqual(new[] { "plan", "floor", "ceiling", "objects", "flags" }, map.Layers.Select(static layer => layer.Name).ToArray());

        MapPortal annex = map.Portals.Single(static portal => portal.Room == FixtureLevel.AnnexSlot);
        string[] row = map.Layers[0].Rows[1 + (9 - 3)].Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.AreEqual(PortalDirection.WallPositiveX, annex.Direction);
        Assert.AreEqual("3", row[0], "The rows run from the highest z down.");
        Assert.AreEqual(annex.Letter, row[^1], "The wall portal is drawn in the east border column.");
        Assert.IsTrue(map.Layers.All(static layer => layer.Legend.Count > 0), "Every grid comes with its legend.");

        Assert.AreEqual(map.Objects[0].Kind, first.Object.Kind, "The index and the list fingerprint of the map address the object for objects.get.");
        Assert.AreEqual(0, map.ObjectsLeft);
    }

    [TestMethod]
    public void TheQueriesRefuseARoomAnAreaAnEmptyFilterAndACutThatDoNotExist()
    {
        CommandRunOutcome[] outcomes = WithFixture(static workspace => new[]
        {
            HostRuns.Run(workspace, TextViewCommandIds.Map, "{\"room\": 99}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TextViewCommandIds.Map, "{\"room\": 0, \"area\": {\"x0\": 8, \"z0\": 0, \"x1\": 12, \"z1\": 2}}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TextViewCommandIds.Map, "{\"room\": 0, \"layers\": []}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TextViewCommandIds.Map, "{\"room\": 0, \"objectKinds\": []}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TextViewCommandIds.Section, "{\"room\": 0, \"axis\": \"x\", \"at\": 10}", asAgent: true).Outcome,
            HostRuns.Run(workspace, TextViewCommandIds.Section, "{\"room\": 0, \"axis\": \"z\", \"at\": 2, \"from\": 5, \"to\": 3}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 6).ToArray(), outcomes);
    }

    [TestMethod]
    public void TheSectionUnderTheCeilingPortalShowsItsLetterAboveTheCeiling_AndItsFingerprintFollowsAChangeOfTheFloor()
    {
        (RoomSectionResult before, RoomSectionResult after) = WithFixture(static workspace =>
        {
            const string arguments = "{\"room\": 0, \"axis\": \"x\", \"at\": 6}";
            RoomSectionResult first = Run<RoomSectionResult>(workspace, TextViewCommandIds.Section, arguments);
            Sector sector = workspace.Level.Rooms[FixtureLevel.HallSlot]!.Sectors[1, 6];

            sector.Floor.XnZn = sector.Floor.XnZp = sector.Floor.XpZn = sector.Floor.XpZp = 512;

            return (first, Run<RoomSectionResult>(workspace, TextViewCommandIds.Section, arguments));
        });

        MapPortal upper = before.Portals.Single(static portal => portal.Room == FixtureLevel.UpperSlot);

        Assert.AreEqual(PortalDirection.Ceiling, upper.Direction);
        Assert.IsTrue(before.Section.Rows[1].Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(upper.Letter), "The top row, above the ceiling, opens into the upper room.");
        Assert.AreNotEqual(before.Fingerprint, after.Fingerprint);
    }

    [TestMethod]
    public void TheQueriesMakeNoStepOfTheUndoHistory()
    {
        int steps = WithFixture(static workspace =>
        {
            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;

            _ = Run<RoomMapResult>(workspace, TextViewCommandIds.Map, "{\"room\": 0}");
            _ = Run<RoomSectionResult>(workspace, TextViewCommandIds.Section, "{\"room\": 0, \"axis\": \"z\", \"at\": 3}");

            return workspace.Undo.Bridge.History.UndoDescriptions.Count - before;
        });

        Assert.AreEqual(0, steps, "A text view only reads the room.");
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
