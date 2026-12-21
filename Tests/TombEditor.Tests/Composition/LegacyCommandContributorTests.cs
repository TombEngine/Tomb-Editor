using CharacterizationRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The legacy commands as commands of the host: one descriptor for each command of the legacy table, under its name, and a run through the host that has the
/// effect of a run of the legacy command.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class LegacyCommandContributorTests
{
    // The event of the undo stack comes when the step is recorded, which for a run of the host is the end of the run (the command is one step), so its place among the other events
    // differs from the direct run and only its count is compared.
    // Commands that the characterization goldens cover: a state of the editor and the configuration, a change of the level with an undo step, a mode switch, and the two commands that
    // ask the user for a confirmation when they have an owner window. The runner of the goldens gives no owner and the host here gives none either (see RunThroughHost), so
    // Delete and DeleteRooms are as silent through the host as they are in the golden.
    [DataTestMethod]
    [DataRow("SwitchTool3")]
    [DataRow("RaiseQA1Click")]
    [DataRow("SwitchGeometryMode")]
    [DataRow("Delete")]
    [DataRow("DeleteRooms")]
    public void ARunThroughTheHostHasTheEffectOfARunOfTheLegacyCommand(string command)
    {
        CommandCase commandCase = CommandCases.Find(command);

        (string Summary, bool Changed) direct = CharacterizationRunner.Run(commandCase, Measure);
        (string Summary, bool Changed) throughHost = CharacterizationRunner.Run(commandCase with { Action = (editor, _) => RunThroughHost(editor, command) }, Measure);

        Assert.IsTrue(direct.Changed, "The legacy command changes the level or the state of the editor.");
        Assert.AreEqual(direct.Summary, throughHost.Summary);
        Assert.IsTrue(direct.Summary.Contains("exception: none", StringComparison.Ordinal), "The command is one that completes.");
    }

    [TestMethod]
    public void TheCatalogHoldsOneUniqueIdForEveryLegacyCommand_AndTheIdsAreTheNamesOfTheGoldenCatalog()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var host = provider.GetRequiredService<CommandHost>();
            // The three commands of the undo contributor (TombEditorUndoContributor: the undo and redo of the Toolkit and the undo of an agent) are in the catalog beside the legacy commands,
            // which stay.
            string[] all = [.. host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];
            string[] undoCommands = [TombEditorUndoContributor.UndoId, TombEditorUndoContributor.RedoId, TombEditorUndoContributor.AgentUndoId];

            CollectionAssert.IsSubsetOf(undoCommands, all);

            // The cores of the command groups (their area.action ids) are in the catalog beside the legacy ids: what a group declares beyond the legacy ids that it claims. Each group has a
            // test of its own for its cores.
            string[] cores =
            [
                .. provider.GetServices<ICommandContributor>().OfType<ICommandGroup>().Cast<ICommandContributor>()
                    .SelectMany(group => group.CreateCommands(host).Select(static descriptor => descriptor.Id).Except(((ICommandGroup)group).ClaimedIds))
            ];

            CollectionAssert.IsSubsetOf(cores, all);

            string[] ids = [.. all.Where(id => !undoCommands.Contains(id) && !cores.Contains(id))];
            string[] legacy = [.. CommandHandler.Commands.Select(static command => command.Name)];
            (string Name, string Type, string FriendlyName)[] golden = ReadGoldenCommands(out int goldenCount);

            Assert.AreEqual(goldenCount, golden.Length, "The header of the golden counts its commands.");
            Assert.AreEqual(goldenCount, ids.Length);
            Assert.AreEqual(ids.Length, ids.Distinct(StringComparer.Ordinal).Count(), "No id is registered twice.");
            CollectionAssert.AreEquivalent(legacy, ids);
            CollectionAssert.AreEquivalent(golden.Select(static command => command.Name).ToArray(), ids);
        });
    }

    [TestMethod]
    public void EveryLegacyCommandIsClaimedByAGroup_SoTheLegacyContributorDeclaresNone()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var host = provider.GetRequiredService<CommandHost>();
            var legacy = provider.GetServices<ICommandContributor>().OfType<LegacyCommandContributor>().Single();
            string[] claimed = [.. provider.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds)];

            CollectionAssert.AreEquivalent(CommandHandler.Commands.Select(static command => command.Name).ToArray(), claimed, "Each command of the legacy table is claimed by one group.");
            Assert.AreEqual(0, legacy.CreateCommands(host).Count(), "The legacy contributor is left with no command.");
        });
    }

    [TestMethod]
    public void EveryDescriptorHasTheFriendlyNameAndTheTypeOfItsCommand_AndTheKindInteractive()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var host = provider.GetRequiredService<CommandHost>();

            foreach (var (name, type, friendlyName) in ReadGoldenCommands(out _))
            {
                Assert.IsTrue(host.Catalog.TryGetDescriptor(name, out CommandDescriptor? descriptor), name);
                Assert.AreEqual(friendlyName, descriptor.Title, name);
                Assert.AreEqual(type, descriptor.Category, name);
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, name + ": no legacy command is open to an agent until its group says so.");
            }
        });
    }

    [TestMethod]
    public void TheContributorResolvesOnceBeforeTheEditorExists()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var contributors = provider.GetServices<ICommandContributor>().ToArray();

            Assert.AreEqual(1, contributors.OfType<LegacyCommandContributor>().Count());
            Assert.IsFalse(provider.GetRequiredService<EditorAccessor>().IsAvailable);
        });
    }

    [TestMethod]
    public void ARunWithoutAnEditorIsAFailedRun()
    {
        StaUiThread.Run(() =>
        {
            using var provider = CreateProvider();

            var result = provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest("SwitchTool3")).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Failed, result.Outcome);
            Assert.IsInstanceOfType(result.Exception, typeof(InvalidOperationException));
        });
    }

    [TestMethod]
    public void DisposingTheContainerDoesNotDisposeTheEditor()
    {
        // Editor.Dispose stops the timer of the autosave, so a timer that is running is the trace of a dispose.
        FieldInfo timerField = typeof(Editor).GetField("_autoSavingTimer", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("The editor has no autosave timer field; the test has to follow the editor.");

        StaUiThread.Run(() =>
        {
            Editor? previous = Editor.Instance;

            try
            {
                using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
                var timer = timerField.GetValue(editor) as DispatcherTimer ?? throw new InvalidOperationException("The autosave timer is not a DispatcherTimer.");

                timer.IsEnabled = true;

                RunThroughHost(editor, "SwitchTool3");

                Assert.IsTrue(timer.IsEnabled, "The container disposed the editor.");

                editor.Dispose();

                Assert.IsFalse(timer.IsEnabled, "The timer is the trace of a dispose, so the test would not notice one.");
            }
            finally
            {
                Editor.Instance = previous;
            }
        });
    }

    // Without a source of the editor the accessor would read Editor.Instance, which an earlier test of the run may have set.
    private static ServiceProvider CreateProvider(Func<Editor?>? getEditor = null)
    {
        var services = new ServiceCollection();

        services.AddTombEditor(getEditor ?? (static () => null));

        return services.BuildServiceProvider();
    }

    private static void RunThroughHost(Editor editor, string id)
    {
        var services = new ServiceCollection();

        // No owner, as the runner of the goldens gives: the commands that ask the user only when they have an owner stay silent.
        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddTombEditor(() => editor);

        using var provider = services.BuildServiceProvider();

        var result = provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

        if (result.Outcome != CommandRunOutcome.Completed)
            throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
    }

    private static (string Summary, bool Changed) Measure(CommandExecution execution)
        => (Summarize(execution), execution.DumpBefore != execution.DumpAfter || execution.EditorBefore != execution.EditorAfter);

    private static string Summarize(CommandExecution execution)
        => string.Join(
            "\n---\n",
            execution.DumpBefore,
            execution.DumpAfter,
            execution.EditorBefore,
            execution.EditorAfter,
            string.Join("\n", execution.Messages),
            string.Join("\n", execution.Events.Where(static line => !line.StartsWith("UndoStackChangedEvent", StringComparison.Ordinal))),
            "undo stack events: " + execution.Events.Count(static line => line.StartsWith("UndoStackChangedEvent", StringComparison.Ordinal)),
            string.Join("\n", execution.ConfigurationChanges),
            "exception: " + (execution.Exception is { } exception ? CharacterizationRunner.DescribeException(exception) : "none"),
            string.Join("\n", execution.RefusedWindows));

    // The commands of the golden catalog: the name, the type and the friendly name of each, from the section that lists them.
    private static (string Name, string Type, string FriendlyName)[] ReadGoldenCommands(out int count)
    {
        string[] lines = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.Goldens, "CommandCatalog.txt")).Split('\n');

        count = int.Parse(lines[0]["commands: ".Length..], CultureInfo.InvariantCulture);

        return [.. lines
            .SkipWhile(static line => !line.StartsWith("# commands (", StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(static line => !line.StartsWith("# menu", StringComparison.Ordinal))
            .Where(static line => CommandLine().IsMatch(line))
            .Select(static line => line.Split(" | ", 4))
            .Select(static parts => (parts[0], parts[1], parts[2]))];
    }

    [GeneratedRegex(@"^[A-Za-z0-9]+ \| ")]
    private static partial Regex CommandLine();
}
