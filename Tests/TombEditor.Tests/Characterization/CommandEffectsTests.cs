using System.IO;
using System.Reflection;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Locks in what the commands of <see cref="CommandHandler"/> do to the level and to the state of the editor, so a change to the command system cannot change
/// the data of a level silently. Each case runs one command on a fresh fixture and is compared with a golden file in <c>Goldens\Commands</c>.
/// </summary>
/// <remarks>
/// Set <c>TE_UPDATE_GOLDENS=1</c> to write the goldens (the tests fail on purpose in that run). Review the diff of the goldens before it is committed.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class CommandEffectsTests
{
    /// <summary>Gets the cases of the commands that are run, one test result each.</summary>
    public static IEnumerable<object[]> Cases
        => CommandCases.All.Select(item => new object[] { item.Command, item.Name });

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(MethodInfo method, object[] data)
        => (string)data[0] + (((string)data[1]).Length == 0 ? string.Empty : "." + (string)data[1]);

    [TestMethod]
    public void TheFixtureLevelIsWhatTheGoldenSays()
    {
        string dump = null!;

        var thread = new Thread(() => dump = LevelTextDump.Create(FixtureLevel.CreateLevel().Level));

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        GoldenFiles.Verify(Path.Combine(GoldenFiles.Goldens, "FixtureLevel.txt"), dump, "The dump of the fixture level");
    }

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCommandDoesWhatTheGoldenSays(string command, string caseName)
    {
        CommandCase commandCase = CommandCases.All.Single(item => item.Command == command && item.Name == caseName);
        CommandRunResult result = CommandRunner.Run(commandCase.Command, commandCase.Name, commandCase.Selection);

        if (result.RefusedWindows.Length > 0)
        {
            Assert.Fail($"The command {command} tried to open a window ({string.Join("; ", result.RefusedWindows)}), which the test refused. "
                + "Add it to SkippedCommands with the reason, or give it a case where it does not open a window.");
        }

        GoldenFiles.Verify(Path.Combine(GoldenFiles.CommandGoldens, commandCase.GoldenFileName), result.Text, $"The effect of {commandCase}");
    }

    [TestMethod]
    public void EveryCommandIsCoveredOrSkippedWithAReason()
    {
        var all = CommandHandler.Commands.Select(command => command.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var covered = CommandCases.All.Select(item => item.Command).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var skipped = SkippedCommands.All.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        CollectionAssert.AreEquivalent(new string[0], all.Except(covered).Except(skipped).ToList(), "These commands are neither covered by a case nor skipped. Add a decision for them.");
        CollectionAssert.AreEquivalent(new string[0], skipped.Except(all).ToList(), "These skipped commands do not exist any more.");
        CollectionAssert.AreEquivalent(new string[0], covered.Intersect(skipped).ToList(), "These commands are both covered and skipped.");

        foreach ((string name, (SkipCategory category, string reason)) in SkippedCommands.All)
            Assert.IsFalse(string.IsNullOrWhiteSpace(reason), $"The skipped command {name} ({category}) has no reason.");
    }

    [TestMethod]
    public void ThereAreNoGoldensOfCommandsThatAreNotRun()
    {
        var expected = CommandCases.All.Select(item => item.GoldenFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string> orphans = Directory.Exists(GoldenFiles.CommandGoldens)
            ? Directory.GetFiles(GoldenFiles.CommandGoldens, "*.txt").Select(path => Path.GetFileName(path)).Where(name => !expected.Contains(name)).ToList()
            : [];

        if (GoldenFiles.Updating)
        {
            foreach (string orphan in orphans)
                File.Delete(Path.Combine(GoldenFiles.CommandGoldens, orphan));

            Assert.Fail($"Deleted {orphans.Count} golden files of commands that are not run. Run the tests again without {GoldenFiles.UpdateVariable}.");
        }

        CollectionAssert.AreEquivalent(new string[0], orphans, "These golden files belong to no case. Delete them.");
    }
}
