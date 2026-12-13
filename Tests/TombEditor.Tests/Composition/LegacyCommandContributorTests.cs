#nullable enable

using CharacterizationRunner = TombEditor.Tests.Characterization.CommandRunner;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Services;
using TombEditor.Tests.Characterization;
using TombLib.LevelData;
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
    // Commands that the characterization goldens cover: a state of the editor and the configuration, a change of the level with an undo step, and a mode switch.
    [DataTestMethod]
    [DataRow("SwitchTool3")]
    [DataRow("RaiseQA1Click")]
    [DataRow("SwitchGeometryMode")]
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
            string[] ids = [.. host.Catalog.Descriptors.Select(static descriptor => descriptor.Id)];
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
    public void TheNarrowViewsOfTheEditorAreTheEditor_AndDisposingTheContainerDoesNotBreakTheOwnerOfTheEditor()
    {
        using var editor = new Editor(new SynchronizationContext(), new Configuration(), Level.CreateSimpleLevel());

        StaUiThread.Run(() =>
        {
            var provider = CreateProvider(() => editor);

            Assert.AreSame(editor, provider.GetRequiredService<IEditorChanges>());
            Assert.AreSame(editor, provider.GetRequiredService<IEditorConfiguration>());
            Assert.AreSame(editor, provider.GetRequiredService<IEditorMode>());
            Assert.AreSame(editor, provider.GetRequiredService<ILevelContext>());
            Assert.AreSame(editor, provider.GetRequiredService<ISelection>());
            Assert.AreSame(editor, provider.GetRequiredService<IShellCommands>());
            Assert.AreSame(editor, provider.GetRequiredService<IUndoService>());

            provider.Dispose();
        });

        // The container disposed the editor as a service it made; the owner disposes it again at the end of the test.
        Assert.IsNotNull(editor.Level);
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
            string.Join("\n", execution.Events),
            string.Join("\n", execution.ConfigurationChanges),
            "exception: " + (execution.Exception is { } exception ? CharacterizationRunner.DescribeException(exception) : "none"),
            string.Join("\n", execution.RefusedWindows));

    // The commands of the golden catalog: the name, the type and the friendly name of each, from the section that lists them.
    private static (string Name, string Type, string FriendlyName)[] ReadGoldenCommands(out int count)
    {
        string[] lines = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.Goldens, "CommandCatalog.txt")).Split('\n');

        count = int.Parse(lines[0]["commands: ".Length..], System.Globalization.CultureInfo.InvariantCulture);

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
