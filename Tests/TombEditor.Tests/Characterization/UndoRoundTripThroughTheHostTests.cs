using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// The undo round trips of <see cref="UndoRoundTripTests"/> once more, with the command run by the command host and undone and redone by <c>edit.undo</c> and <c>edit.redo</c>: the level
/// after the undo and after the redo is what the golden of the case says, and the command is one step however many pushes it makes.
/// </summary>
/// <remarks>
/// The goldens are the oracle of the text, minus the two lines that count steps: those are measured against a run of the interactive command in the same test.
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class UndoRoundTripThroughTheHostTests
{
    private const int StepLimit = 100;

    /// <summary>Gets the cases of the round trips, which are the cases of the direct test.</summary>
    public static IEnumerable<object[]> Cases
        => UndoRoundTripTests.Cases;

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(System.Reflection.MethodInfo method, object[] data)
        => UndoRoundTripTests.DisplayName(method, data);

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void TheCommandRunByTheHostIsOneStep_AndItsUndoAndRedoDoWhatTheGoldenSays(string command, string caseName)
    {
        CommandCase commandCase = CommandCases.Find(command, caseName);
        string golden = CharacterizationPaths.Read(Path.Combine(CharacterizationPaths.UndoGoldens, commandCase.GoldenName + ".txt"));

        int directSteps = CommandRunner.Run(commandCase with { Action = (editor, handles) => RunDirect(commandCase, editor, handles) }, static execution => execution.Editor.UndoManager.Bridge.History.UndoDescriptions.Count);
        int stepsBefore = 0;
        int stepsAfter = 0;

        string text = CommandRunner.Run(
            commandCase with { Action = (editor, handles) => RunThroughTheHost(commandCase, editor, handles, out stepsBefore, out stepsAfter) },
            execution => Describe(execution),
            withoutUiState: true);

        // The direct run counts the steps of the whole case; the steps of the command are what the history gained while it ran (the prelude and the setup came first).
        Assert.AreEqual(Math.Min(1, directSteps - stepsBefore), stepsAfter - stepsBefore, "A command is one step through the host, however many pushes it makes.");
        Assert.AreEqual(StripStepCounts(golden), StripStepCounts(text), "The undo and the redo through the host leave the level as the golden of the direct run says.");
    }

    private static int RunDirect(CommandCase commandCase, Editor editor, FixtureHandles handles)
    {
        if (commandCase.Action is { } action)
            action(editor, handles);
        else
            CommandHandler.GetCommand(commandCase.Command).Execute(new CommandArgs(null, editor.Service<LevelSession>()));

        return editor.UndoManager.Bridge.History.UndoDescriptions.Count;
    }

    // The run of the case: the command goes through the host like a key or a menu entry (no owner window, as the runner of the goldens gives). A case that names its own action (a
    // deletion that no single command makes) runs that action, which is not a command run, so its pushes stay separate steps.
    private static void RunThroughTheHost(CommandCase commandCase, Editor editor, FixtureHandles handles, out int stepsBefore, out int stepsAfter)
    {
        stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;

        if (commandCase.Action is { } action)
        {
            action(editor, handles);
        }
        else
        {
            var services = new ServiceCollection();

            services.AddSingleton<Func<IWindowOwner?>>(static () => null);
            services.AddStateOf(editor);
            services.AddTombEditor(() => editor);

            using var provider = services.BuildServiceProvider();

            var result = provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(commandCase.Command)).GetAwaiter().GetResult();

            if (result.Outcome != CommandRunOutcome.Completed)
                throw result.Exception ?? new InvalidOperationException(result.Outcome + ": " + result.Message);
        }

        stepsAfter = editor.UndoManager.Bridge.History.UndoDescriptions.Count;
    }

    private static string Describe(CommandExecution execution)
    {
        Assert.AreEqual(0, execution.RefusedWindows.Length, "The command tried to open a window: " + string.Join("; ", execution.RefusedWindows));

        Editor editor = execution.Editor;
        LevelDumpOptions options = LevelDumpOptions.WithoutUiState;
        string fixture = execution.DumpBeforeWithoutUiState;
        string afterCommand = execution.DumpAfterWithoutUiState;
        var text = new StringBuilder();

        // The undo and the redo are run by the host, from a provider of their own: the history is the one of the editor.
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);
        services.AddStateOf(editor);
        services.AddTombEditor(() => editor);

        using var provider = services.BuildServiceProvider();

        var host = provider.GetRequiredService<CommandHost>();

        void Run(string id)
        {
            var result = host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
        }

        text.AppendLine("command: " + execution.Command.Name);
        text.AppendLine("case: " + (execution.Case.Name.Length == 0 ? "(primary)" : execution.Case.Name));
        text.AppendLine("outcome of the command: " + (execution.Exception is { } exception ? "threw " + CommandRunner.DescribeException(exception) : "completed"));
        text.AppendLine("level changed by the command: " + Count(fixture, afterCommand));

        int undoSteps = 0;

        while (host.CanRun("edit.undo") && undoSteps < StepLimit)
        {
            Run("edit.undo");
            undoSteps++;
        }

        string afterUndo = execution.Dump(options);
        int redoSteps = 0;

        while (host.CanRun("edit.redo") && redoSteps < StepLimit)
        {
            Run("edit.redo");
            redoSteps++;
        }

        string afterRedo = execution.Dump(options);

        text.AppendLine("undo depth after the command: " + undoSteps);
        text.AppendLine("redo depth after the undo: " + redoSteps);
        text.AppendLine("undo restores the fixture: " + Verdict(fixture, afterUndo));
        AppendDifference(text, fixture, afterUndo);
        text.AppendLine("redo restores the level after the command: " + Verdict(afterCommand, afterRedo));
        AppendDifference(text, afterCommand, afterRedo);
        text.AppendLine("undo and redo possible at the end: " + editor.UndoManager.UndoPossible + " / " + editor.UndoManager.RedoPossible);

        return text.ToString();
    }

    private static string StripStepCounts(string text)
        => StepCountLine().Replace(text.Replace("\r\n", "\n", StringComparison.Ordinal), string.Empty);

    private static string Count(string expected, string actual)
        => LineDiff.Compare(expected, actual).Count is var count and > 0 ? $"yes ({count} lines)" : "no";

    private static string Verdict(string expected, string actual)
        => LineDiff.Compare(expected, actual).Count is var count and > 0 ? $"no, {count} lines differ" : "yes";

    private static void AppendDifference(StringBuilder text, string expected, string actual)
    {
        foreach (string line in LineDiff.Compare(expected, actual))
            text.AppendLine("  " + line);
    }

    [GeneratedRegex("^(undo depth after the command|redo depth after the undo): \\d+\\n", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex StepCountLine();
}
