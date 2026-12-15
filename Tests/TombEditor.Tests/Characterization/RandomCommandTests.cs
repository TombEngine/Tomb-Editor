using System.Text.RegularExpressions;
using TestSupport;
using TombLib;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The commands that change the geometry at random cannot have a golden. These tests check what must hold whatever the random numbers are: only the sectors of the
/// selection change, a changed height differs by a multiple of the step height, and one undo restores the fixture exactly.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class RandomCommandTests
{
    private const int Increment = 256;
    private const int Runs = 6;

    private static readonly RectangleInt2 s_area = new(2, 2, 5, 4);

    /// <summary>Gets the names of the random commands.</summary>
    public static IEnumerable<object[]> Commands
        =>
        [
            ["SmoothRandomFloorUp"],
            ["SmoothRandomFloorDown"],
            ["SmoothRandomCeilingUp"],
            ["SmoothRandomCeilingDown"],
            ["SharpRandomFloorUp"],
            ["SharpRandomFloorDown"],
            ["SharpRandomCeilingUp"],
            ["SharpRandomCeilingDown"]
        ];

    [GeneratedRegex(@"^room\[(?<room>\d+)\] sector\[(?<x>\d+),(?<z>\d+)\] type=")]
    private static partial Regex SectorLine();

    [GeneratedRegex(@"(?:XnZp|XpZp|XpZn|XnZn)=(?<value>-?\d+)")]
    private static partial Regex Height();

    [TestMethod]
    public void TheRandomCommandsAreTheSkippedOnesOfTheRandomCategory()
    {
        string[] tested = Commands.Select(item => (string)item[0]).Order(StringComparer.Ordinal).ToArray();
        string[] skipped = SkippedCommands.All.Where(pair => pair.Value.Category == SkipCategory.Random).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(skipped, tested);
    }

    [TestMethod]
    [DynamicData(nameof(Commands), DynamicDataSourceType.Property)]
    public void ARandomCommandKeepsToTheSelectionAndTheStepHeightAndOneUndoRestoresTheFixture(string command)
        => CheckInvariants(command, throughTheHost: false);

    [TestMethod]
    [DynamicData(nameof(Commands), DynamicDataSourceType.Property)]
    public void ARandomCommandRunByTheHostKeepsToTheSelectionAndTheStepHeightAndOneUndoRestoresTheFixture(string command)
        => CheckInvariants(command, throughTheHost: true);

    private static void CheckInvariants(string command, bool throughTheHost)
    {
        int changedRuns = 0;

        for (int run = 0; run < Runs; run++)
        {
            var commandCase = new CommandCase(command, string.Empty, Selection.InSectors);

            if (throughTheHost)
                commandCase = commandCase with { Action = (editor, _) => HostRuns.RunToCompletion(editor, command) };

            bool changed = CommandRunner.Run(commandCase, execution =>
            {
                Assert.IsNull(execution.Exception, "The command threw " + execution.Exception);
                Assert.AreEqual(0, execution.RefusedWindows.Length);

                List<string> difference = LineDiff.Compare(execution.DumpBeforeWithoutUiState, execution.DumpAfterWithoutUiState);

                AssertOnlyTheSelectionChanged(difference);
                AssertStepHeights(difference);

                int undoSteps = 0;

                while (execution.Editor.UndoManager.UndoPossible && undoSteps < 10)
                {
                    execution.Editor.UndoManager.Undo();
                    undoSteps++;
                }

                string restored = execution.Dump(LevelDumpOptions.WithoutUiState);

                Assert.AreEqual(execution.DumpBeforeWithoutUiState, restored,
                    $"Undo did not restore the fixture:{Environment.NewLine}{LineDiff.Describe(execution.DumpBeforeWithoutUiState, restored)}");
                Assert.AreEqual(1, undoSteps, "One command should be one undo step.");

                return difference.Count > 0;
            }, withoutUiState: true);

            if (changed)
                changedRuns++;
        }

        Assert.IsTrue(changedRuns > 0, $"{command} changed nothing in {Runs} runs, so the invariants were never tested.");
    }

    // Only lines of sectors inside the selection of the hall may differ, apart from the checksum of the geometry that the room built again.
    private static void AssertOnlyTheSelectionChanged(List<string> difference)
    {
        foreach (string line in difference)
        {
            string content = line[2..];

            if (content.StartsWith("room[0] geometry ", StringComparison.Ordinal))
                continue;

            Match match = SectorLine().Match(content);

            Assert.IsTrue(match.Success, "A line other than a sector changed: " + line);
            Assert.AreEqual("0", match.Groups["room"].Value, "A sector of another room changed: " + line);
            Assert.IsTrue(s_area.Contains(new VectorInt2(int.Parse(match.Groups["x"].Value), int.Parse(match.Groups["z"].Value))), "A sector outside the selection changed: " + line);
        }
    }

    // A changed sector (a '-' line and a '+' line with the same address) has every height moved by a multiple of the step height. A sector without a '-' line
    // was a default sector: floor 0 and ceiling 3072 on all four corners.
    private static void AssertStepHeights(List<string> difference)
    {
        Dictionary<string, int[]> Heights(char sign)
            => difference.Where(line => line[0] == sign && SectorLine().IsMatch(line[2..]))
                .ToDictionary(line => line[2..line.IndexOf(" type=", StringComparison.Ordinal)], line => Height().Matches(line).Select(match => int.Parse(match.Groups["value"].Value)).ToArray());

        int[] defaultHeights = [0, 0, 0, 0, 3072, 3072, 3072, 3072];
        Dictionary<string, int[]> before = Heights('-');
        Dictionary<string, int[]> after = Heights('+');

        foreach ((string address, int[] heights) in after)
        {
            int[] original = before.GetValueOrDefault(address) ?? defaultHeights;

            for (int i = 0; i < Math.Min(heights.Length, original.Length); i++)
                Assert.AreEqual(0, (heights[i] - original[i]) % Increment, $"A height of {address} changed by {heights[i] - original[i]}, which is no multiple of {Increment}.");
        }
    }
}
