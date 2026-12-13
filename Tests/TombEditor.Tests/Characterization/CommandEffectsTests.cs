using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using TestSupport;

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
    private static readonly string[] s_cultures = ["sv-SE", "nb-NO", "fi-FI", "de-DE"];

    /// <summary>Gets the cases of the commands that are run, one test result each.</summary>
    public static IEnumerable<object[]> Cases
        => CommandCases.All.Select(item => new object[] { item.Command, item.Name });

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(MethodInfo method, object[] data)
        => (string)data[0] + (((string)data[1]).Length == 0 ? string.Empty : "." + (string)data[1]);

    [TestMethod]
    public void TheFixtureLevelIsWhatTheGoldenSays()
        => Golden.Verify(CharacterizationPaths.Goldens, "FixtureLevel", StaWorker.Run("The dump of the fixture", () => LevelTextDump.Create(FixtureLevel.CreateLevel().Level)));

    [TestMethod]
    public void TheLegacyFixtureLevelIsWhatTheGoldenSays()
        => Golden.Verify(CharacterizationPaths.Goldens, "FixtureLevelTr2", StaWorker.Run("The dump of the legacy fixture", () => LevelTextDump.Create(FixtureLevel.CreateLevel(FixtureKind.Tr2).Level)));

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCommandDoesWhatTheGoldenSays(string command, string caseName)
    {
        CommandCase commandCase = CommandCases.Find(command, caseName);

        (string text, string[] refused) = CommandRunner.Run(commandCase, execution => (CommandReport.Create(execution), execution.RefusedWindows));

        if (refused.Length > 0)
        {
            Assert.Fail($"The command {command} tried to open a window ({string.Join("; ", refused)}), which the test refused. "
                + "Add it to SkippedCommands with the reason, or give it a case where it does not open a window.");
        }

        Golden.Verify(CharacterizationPaths.CommandGoldens, commandCase.GoldenName, text);
    }

    [TestMethod]
    public void TheDumpOfTheFixtureDoesNotDependOnTheCultureOfTheThread()
    {
        if (Golden.Updating)
            Assert.Inconclusive("The goldens are being written.");

        string expected = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.Goldens, "FixtureLevel.txt"));

        foreach (string name in s_cultures)
        {
            string dump = StaWorker.Run("The dump under " + name, () =>
            {
                // The worker is invariant by default; this one thread takes the culture of the machine of a user.
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(name);

                return LevelTextDump.Create(FixtureLevel.CreateLevel().Level);
            });

            Assert.AreEqual(expected, Golden.Normalize(dump), $"The dump under {name} differs:{Environment.NewLine}{LineDiff.Describe(expected, Golden.Normalize(dump))}");
        }
    }

    [TestMethod]
    public void TheTextOfACommandDoesNotDependOnTheCultureOfTheMachine()
    {
        if (Golden.Updating)
            Assert.Inconclusive("The goldens are being written.");

        // The goldens whose text has a negative number: a culture that writes another minus sign would change it.
        CommandCase[] negative = CommandCases.All
            .Where(item => Regex.IsMatch(CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.CommandGoldens, item.GoldenName + ".txt")), @"[=(,]-\d"))
            .Take(6)
            .ToArray();

        Assert.IsTrue(negative.Length >= 3, "The test needs goldens with negative numbers.");

        CultureInfo? previous = CultureInfo.DefaultThreadCurrentCulture;
        CultureInfo? previousUi = CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            foreach (string name in new[] { "sv-SE", "de-DE" })
            {
                // A thread that is created now starts with this culture, as a thread of a machine with this setting would.
                CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo(name);
                CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(name);

                foreach (CommandCase commandCase in negative)
                {
                    string text = CommandRunner.Run(commandCase, CommandReport.Create);
                    string expected = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.CommandGoldens, commandCase.GoldenName + ".txt"));

                    Assert.AreEqual(expected, Golden.Normalize(text), $"{commandCase} under {name} differs:{Environment.NewLine}{LineDiff.Describe(expected, Golden.Normalize(text))}");
                }
            }
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = previous;
            CultureInfo.DefaultThreadCurrentUICulture = previousUi;
        }
    }

    [TestMethod]
    public void EveryCommandIsCoveredOrSkippedWithAReason()
    {
        var all = CommandHandler.Commands.Select(command => command.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var covered = CommandCases.All.Select(item => item.Command).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var skipped = SkippedCommands.All.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        CollectionAssert.AreEquivalent(Array.Empty<string>(), all.Except(covered).Except(skipped).ToList(), "These commands are neither covered by a case nor skipped. Add a decision for them.");
        CollectionAssert.AreEquivalent(Array.Empty<string>(), skipped.Except(all).ToList(), "These skipped commands do not exist any more.");
        CollectionAssert.AreEquivalent(Array.Empty<string>(), covered.Intersect(skipped).ToList(), "These commands are both covered and skipped.");

        foreach ((string name, (SkipCategory category, string reason)) in SkippedCommands.All)
            Assert.IsFalse(string.IsNullOrWhiteSpace(reason), $"The skipped command {name} ({category}) has no reason.");
    }

    [TestMethod]
    public void TheOverrideTablesNameCommandsThatAreRun()
    {
        var all = CommandHandler.Commands.Select(command => command.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (string key in CommandCases.OverrideKeys.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            Assert.IsTrue(all.Contains(key), $"The override table names {key}, which is no command.");
            Assert.IsFalse(SkippedCommands.All.ContainsKey(key), $"The override table names {key}, which is skipped, so its entry is never used.");
        }
    }

    [TestMethod]
    public void ThereAreNoGoldensOfCommandsThatAreNotRun()
    {
        var expected = CommandCases.All.Select(item => item.GoldenName + ".txt").ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string> orphans = Directory.Exists(CharacterizationPaths.CommandGoldens)
            ? Directory.GetFiles(CharacterizationPaths.CommandGoldens, "*.txt").Select(path => Path.GetFileName(path)).Where(name => !expected.Contains(name)).ToList()
            : [];

        if (Golden.Updating)
        {
            foreach (string orphan in orphans)
                File.Delete(Path.Combine(CharacterizationPaths.CommandGoldens, orphan));

            Assert.Fail($"Deleted {orphans.Count} golden files of commands that are not run. Run the tests again without {Golden.UpdateVariable}.");
        }

        CollectionAssert.AreEquivalent(Array.Empty<string>(), orphans, "These golden files belong to no case. Delete them.");
    }
}
