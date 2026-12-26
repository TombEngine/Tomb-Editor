using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Playability;
using TombEditor.Tests.Characterization;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The query that plays the level through from Lara's start (<c>level.playability</c>) through the real host: its English text, the rooms and sectors that Lara reaches in the fixture
/// with the reason for those she does not, the filters and the pages, the refusal of arguments that do not fit, and no step of the undo history. The play-through itself is tested in
/// <c>TombLib.Tests</c>.
/// </summary>
[TestClass]
[DoNotParallelize]
public class PlayabilityQueryTests
{
    private static readonly GroupCommandRow[] s_rows = [new(PlayabilityCommandIds.Check, CommandKind.Query, "Playability.Check")];

    [TestMethod]
    public void TheCoreOfTheGroupIsAQueryWithItsEnglishText_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<PlayabilityCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void WithoutLaraNothingIsReached_AndEveryRoomSaysWhy()
    {
        PlayabilityResult result = WithFixture(static editor => Run(editor, "{\"kinds\": [\"room\"]}"));

        Assert.IsNull(result.Start);
        Assert.IsTrue(result.Entries.All(static entry => !entry.Reached && entry.Message == PlayabilityText.NoStart.Message));
    }

    [TestMethod]
    public void FromTheHallLaraReachesTheHallAndTheAnnex_ButNotTheWaterAboveOrTheIsland()
    {
        (PlayabilityResult rooms, PlayabilityResult unreachedSectors, PlayabilityResult nextPage) = WithFixture(static editor =>
        {
            FixtureLevel.PlaceLara(editor.Level);

            return (
                Run(editor, "{\"kinds\": [\"room\"]}"),
                Run(editor, "{\"kinds\": [\"sector\"], \"room\": " + FixtureLevel.UpperSlot + ", \"limit\": 2}"),
                Run(editor, "{\"kinds\": [\"sector\"], \"room\": " + FixtureLevel.UpperSlot + ", \"limit\": 2, \"offset\": 2}"));
        });

        Assert.AreEqual((FixtureLevel.HallSlot, 7, 7), (rooms.Start?.Room, rooms.Start?.X, rooms.Start?.Z));
        Assert.AreEqual((4, 2), (rooms.Counts.Single(static count => count.Kind == PlayEntryKind.Room).Total, rooms.Counts.Single(static count => count.Kind == PlayEntryKind.Room).Reached));

        PlayEntry upper = rooms.Entries.Single(static entry => entry.Room == FixtureLevel.UpperSlot);
        PlayEntry island = rooms.Entries.Single(static entry => entry.Room == FixtureLevel.IslandSlot);
        Assert.AreEqual((false, PlayProblem.NotReached), (upper.Reached, upper.Problem));
        StringAssert.Contains(upper.Message, "though portals join it", "A ceiling portal joins the water of the upper room to the hall, but Lara does not get up into it.");
        StringAssert.Contains(island.Message, "no chain of portals");
        Assert.IsTrue(rooms.Entries.Take(2).All(static entry => !entry.Reached), "The rooms Lara does not reach come first.");

        PlayEntry hall = rooms.Entries.Single(static entry => entry.Room == FixtureLevel.HallSlot);
        Assert.AreEqual((true, (int?)0, hall.Sectors), (hall.Reached, hall.Step, hall.ReachedSectors));

        Assert.AreEqual((16, 14), (unreachedSectors.Total, unreachedSectors.Remaining), "The upper room has 16 sectors of water, none reached.");
        Assert.IsTrue(unreachedSectors.Entries.All(static entry => entry.Kind == PlayEntryKind.Sector && entry.Room == FixtureLevel.UpperSlot && !entry.Reached));
        Assert.AreNotEqual((unreachedSectors.Entries[0].X, unreachedSectors.Entries[0].Z), (nextPage.Entries[0].X, nextPage.Entries[0].Z), "The second page starts where the first ended.");
        Assert.AreNotEqual(unreachedSectors.Fingerprint, nextPage.Fingerprint);
    }

    [TestMethod]
    public void ALevelThatNoTriggerFinishesGetsAHint_WhichGoesWithTheFirstFinishTrigger()
    {
        (PlayabilityResult without, PlayabilityResult with) = WithFixture(static editor =>
        {
            FixtureLevel.PlaceLara(editor.Level);
            Room hall = editor.Level.Rooms[FixtureLevel.HallSlot]!;

            foreach (TriggerInstance finish in hall.Triggers.Where(static trigger => trigger.TargetType == TriggerTargetType.FinishLevel).ToArray())
                hall.RemoveObject(editor.Level, finish);

            PlayabilityResult before = Run(editor, null);

            hall.AddObject(editor.Level, new TriggerInstance(new RectangleInt2(7, 7, 7, 7))
            {
                TargetType = TriggerTargetType.FinishLevel,
                Target = new TriggerParameterUshort(0),
                Timer = new TriggerParameterUshort(0)
            });

            return (before, Run(editor, null));
        });

        Assert.IsNull(without.Finishable);
        StringAssert.Contains(without.FinishHint, "No trigger finishes the level");
        Assert.IsNotNull(with.Finishable);
        Assert.IsNull(with.FinishHint);
    }

    [TestMethod]
    public void TheQueryRefusesAFlipRoomAMissingRoomAndAPageThatDoNotFit()
    {
        CommandRunOutcome[] outcomes = WithFixture(static editor => new[]
        {
            HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"room\": " + FixtureLevel.FlippedSlot + "}", asAgent: true).Outcome,
            HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"room\": 99}", asAgent: true).Outcome,
            HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"limit\": 0}", asAgent: true).Outcome,
            HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"limit\": 201}", asAgent: true).Outcome,
            HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"offset\": -1}", asAgent: true).Outcome
        });

        CollectionAssert.AreEqual(Enumerable.Repeat(CommandRunOutcome.InvalidArguments, 5).ToArray(), outcomes);
    }

    [TestMethod]
    public void WithItsFlipMapOnTheFlipRoomIsAnswered_AndItsBaseRoomAndAFlipRoomThatIsNotThereAreRefused()
    {
        (PlayabilityResult flipped, CommandRunOutcome both, CommandRunOutcome wrongLink) = WithFixture(static editor =>
        {
            int group = editor.Level.Rooms[FixtureLevel.FlippedSlot].AlternateGroup;
            string flipMaps = "\"flipMaps\": [" + group + "]";
            int baseSlot = Array.IndexOf(editor.Level.Rooms, editor.Level.Rooms[FixtureLevel.FlippedSlot].AlternateBaseRoom);

            return (Run(editor, "{" + flipMaps + ", \"room\": " + FixtureLevel.FlippedSlot + "}"),
                HostRuns.Run(editor, PlayabilityCommandIds.Check, "{" + flipMaps + ", \"room\": " + baseSlot + "}", asAgent: true).Outcome,
                HostRuns.Run(editor, PlayabilityCommandIds.Check, "{\"links\": [{\"from\": {\"room\": " + FixtureLevel.FlippedSlot + ", \"x\": 1, \"z\": 1}, \"to\": {\"room\": 0, \"x\": 1, \"z\": 1}}]}", asAgent: true).Outcome);
        });

        Assert.IsTrue(flipped.Entries.Count > 0 && flipped.Entries.All(static entry => entry.Room == FixtureLevel.FlippedSlot));
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, both);
        Assert.AreEqual(CommandRunOutcome.InvalidArguments, wrongLink);
    }

    [TestMethod]
    public void TheQueryMakesNoStepOfTheUndoHistory()
    {
        int steps = WithFixture(static editor =>
        {
            FixtureLevel.PlaceLara(editor.Level);
            int before = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

            _ = Run(editor, null);

            return editor.UndoManager.Bridge.History.UndoDescriptions.Count - before;
        });

        Assert.AreEqual(0, steps, "The check only reads the level.");
    }

    private static PlayabilityResult Run(Editor editor, string? argumentsJson)
    {
        CommandRunResult run = HostRuns.Run(editor, PlayabilityCommandIds.Check, argumentsJson, asAgent: true);

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);

        return run.ReadValue<PlayabilityResult>()!;
    }

    private static T WithFixture<T>(Func<Editor, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (editor, _) => value = body(editor));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
