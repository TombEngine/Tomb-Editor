using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Runtime.CompilerServices;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.LevelStyle;
using TombEditor.Sessions;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The query that holds the proportions of the level against the sample levels of a design guide (<c>level.style</c>): its English text, the ranges and the rooms that it names, a style that
/// is unknown or has no numbers, a level with little or nothing in it, and a level that stays unchanged. The measuring itself is tested in <c>TombLib.Data.Tests</c>.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelStyleQueryTests
{
    private const string Style = "tomb-raider-4";

    private static readonly GroupCommandRow[] s_rows = [new(LevelStyleCommandIds.Measure, CommandKind.Query, "LevelStyle.Measure")];
    private static readonly StyleNumbers s_samples = new(1, new Dictionary<LevelMeasure, MeasureRange> { [LevelMeasure.LargestRoom] = new(1, 2, 3) });

    [TestMethod]
    public void TheCoreOfTheGroupIsAQueryWithItsEnglishText_AndTheGroupClaimsNoInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = GroupHostRig.Create(null, localized: true);

            GroupCommandRow.Verify(rig.Host, s_rows);
            Assert.AreEqual(0, rig.Services.GetServices<ICommandGroup>().OfType<LevelStyleCommandContributor>().Single().ClaimedIds.Count);
        });
    }

    [TestMethod]
    public void TheQueryMeasuresTheLevel_AndLeavesItUnchanged()
    {
        (CommandRunResult run, bool changed, int steps) = WithFixture(static workspace =>
        {
            workspace.Document.MarkSaved();
            int before = workspace.Undo.Bridge.History.UndoDescriptions.Count;
            CommandRunResult answer = HostRuns.Run(workspace, LevelStyleCommandIds.Measure, $$"""{"style": "{{Style}}"}""", asAgent: true);

            return (answer, workspace.Document.HasUnsavedChanges, workspace.Undo.Bridge.History.UndoDescriptions.Count - before);
        });

        Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, run.Message);
        Assert.AreEqual((false, 0), (changed, steps));

        LevelStyleResult result = run.ReadValue<LevelStyleResult>()!;

        Assert.AreEqual(Enum.GetValues<LevelMeasure>().Length, result.Numbers.Count);
        Assert.IsNotNull(result.SampleLevels);
        Assert.IsTrue(result.Numbers.All(static number => number.Highest is not null));
    }

    [TestMethod]
    public void AnUnknownStyleIsRefused_WithTheStylesThereAre()
    {
        // The style is checked before the level is read, so a session without a level is enough.
        var services = new LevelStyleServices((LevelSession)RuntimeHelpers.GetUninitializedObject(typeof(LevelSession)));
        string message = Assert.ThrowsException<CommandInvalidArgumentsException>(() => services.Measure(new LevelStyleArguments("tomb-raider-2"))).Message;

        StringAssert.Contains(message, Style);
    }

    [TestMethod]
    public void ALargeBoxLiesOutsideTheRange_AndIsNamed()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        int box = Array.IndexOf(builder.Level.Rooms, builder.AddRoom("Box", 30, 30, slot: 3).Room);

        builder.AddRoom("Corridor", 3, 8, new VectorInt3(40, 0, 0));

        LevelStyleResult result = LevelStyleServices.Compare(builder.Build(), Style, s_samples);
        LevelStyleNumber largest = NumberOf(result, LevelMeasure.LargestRoom);

        Assert.AreEqual((784.0, 1.0, 2.0, 3.0, RangePlace.Above), (largest.Value, largest.Lowest, largest.Middle, largest.Highest, largest.Place));
        Assert.AreEqual((box, "Box", 784.0), (largest.Rooms[0].Room, largest.Rooms[0].Name, largest.Rooms[0].Value));
        Assert.AreEqual(2, result.Rooms);
        StringAssert.Contains(result.Reading, "few rooms (2)");
        Assert.AreEqual(RangePlace.Unknown, NumberOf(result, LevelMeasure.Lights).Place, "The numbers of the style need not hold every measure.");
    }

    [TestMethod]
    public void AStyleWithoutNumbersStillAnswersThoseOfTheLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        builder.AddRoom("Room", 6, 6);

        LevelStyleResult result = LevelStyleServices.Compare(builder.Build(), "another", null);

        Assert.IsNull(result.SampleLevels);
        StringAssert.Contains(result.Reading, "no numbers of sample levels");
        Assert.AreEqual(16.0, NumberOf(result, LevelMeasure.UsualRoom).Value);
        Assert.IsTrue(result.Numbers.All(static number => number is { Lowest: null, Highest: null, Place: RangePlace.Unknown, Rooms.Count: 0 }));
    }

    [TestMethod]
    public void AnEmptyLevelSaysThatThereIsNothingToMeasure()
    {
        LevelStyleResult result = LevelStyleServices.Compare(new LevelBuilder(TRVersion.Game.TR4).Build(), Style, s_samples);

        Assert.AreEqual((0, 0), (result.Rooms, result.FloorSectors));
        StringAssert.Contains(result.Reading, "nothing to measure");
        Assert.IsTrue(result.Numbers.All(static number => number.Value is null && number.Place == RangePlace.Unknown));
    }

    private static LevelStyleNumber NumberOf(LevelStyleResult result, LevelMeasure measure)
        => result.Numbers.Single(number => number.Measure == measure);

    private static T WithFixture<T>(Func<Workspace, T> body)
    {
        T? value = default;
        var commandCase = new CommandCase("SwitchTool3", string.Empty, Characterization.Selection.InRoom, Action: (workspace, _) => value = body(workspace));
        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, failure?.ToString());

        return value!;
    }
}
