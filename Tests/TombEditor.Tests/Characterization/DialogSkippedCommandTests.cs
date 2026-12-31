using System.Text;
using System.Text.RegularExpressions;
using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Checks the reason of every command that is skipped because it opens a dialog: each is run under the window guard, and must try to create a window or hit
/// the dialog detector of the runner. A command that does not is wrongly skipped and has to be covered or get a true reason. The golden <c>DialogSkips.txt</c>
/// says what each command did (the class and the title of the refused window, or the exception with the dialog or the missing service), so a command cannot pass
/// for another reason than a dialog without the golden changing.
/// </summary>
/// <remarks>
/// The commands of the category <see cref="SkipCategory.DialogService"/> fail earlier, when their dialog view model asks for a service that a headless run does not
/// have; their test checks that this is exactly what happens, and the golden says which service.
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class DialogSkippedCommandTests
{
    /// <summary>Gets the commands that are skipped for opening a dialog.</summary>
    public static IEnumerable<object[]> Commands
        => Names(SkipCategory.Dialog);

    /// <summary>Gets the commands that are skipped because their dialog view model needs a service.</summary>
    public static IEnumerable<object[]> ServiceCommands
        => Names(SkipCategory.DialogService);

    // The service locator and the container say it in different words.
    [GeneratedRegex(@"^(Service of type (?<type>\S+) is not registered\.|Unable to resolve service for type '(?<type>[^']+)' while attempting to activate .+)$")]
    private static partial Regex MissingService();

    [TestMethod]
    [DynamicData(nameof(Commands), DynamicDataSourceType.Property)]
    public void ACommandThatIsSkippedForADialogOpensOne(string command)
    {
        if (Probe(command, execution => execution.RefusedWindows.Length > 0 ? string.Join("; ", execution.RefusedWindows) : null) is null)
            Assert.Fail($"The command {command} is skipped for opening a dialog ({SkippedCommands.All[command].Reason}), but it opened no window under any selection. Cover it or give it a true reason.");
    }

    [TestMethod]
    [DynamicData(nameof(ServiceCommands), DynamicDataSourceType.Property)]
    public void ACommandThatBuildsADialogViewModelFailsOnAMissingService(string command)
    {
        if (Probe(command, DescribeMissingService) is null)
            Assert.Fail($"The command {command} is skipped because its dialog view model needs a service that is not registered, but it failed in no such way under any selection. Give it a true reason.");
    }

    [TestMethod]
    public void TheDialogsOfTheSkippedCommandsAreWhatTheGoldenSays()
    {
        var text = new StringBuilder("# command | selection | what the command tried (the window class and title, or the exception with the dialog or the missing service)\n");

        foreach (string command in Commands.Select(item => (string)item[0]))
            AppendLine(text, command, Probe(command, execution => execution.RefusedWindows.Length > 0 ? string.Join("; ", execution.RefusedWindows) : null));

        text.Append("\n# commands whose dialog view model fails before the dialog is shown: command | selection | the missing service\n");

        foreach (string command in ServiceCommands.Select(item => (string)item[0]))
            AppendLine(text, command, Probe(command, DescribeMissingService));

        Golden.Verify(CharacterizationPaths.Goldens, "DialogSkips", text.ToString());
    }

    private static IEnumerable<object[]> Names(SkipCategory category)
        => SkippedCommands.All.Where(pair => pair.Value.Category == category).Select(pair => new object[] { pair.Key }).OrderBy(item => (string)item[0], StringComparer.Ordinal);

    private static void AppendLine(StringBuilder text, string command, (string Selection, string What)? probe)
        => text.Append(command).Append(" | ").Append(probe?.Selection ?? "-").Append(" | ").Append(probe?.What ?? "(nothing)").Append('\n');

    private static string? DescribeMissingService(CommandExecution execution)
        => execution.Exception is InvalidOperationException exception && MissingService().Match(exception.Message) is { Success: true } missing
            && (missing.Groups["type"].Value.EndsWith("ILocalizationService", StringComparison.Ordinal) || missing.Groups["type"].Value.EndsWith("IMessageService", StringComparison.Ordinal))
            ? "InvalidOperationException: service " + missing.Groups["type"].Value + " is not registered"
            : null;

    // Runs the command under the guard with a few selections and returns the first for which the check says what the command did.
    private static (string Selection, string What)? Probe(string command, Func<CommandExecution, string?> check)
    {
        Selection[] selections =
        [
            CommandCases.DefaultSelection(CommandHandler.GetCommand(command).Type),
            Selection.InSectors,
            Selection.InRoom,
            Selection.InMap,
            Selection.InMapAll,
            Selection.Object("Door"),
            Selection.Object("SwitchTrigger")
        ];

        foreach (Selection selection in selections)
        {
            string? what = CommandRunner.Run(new CommandCase(command, string.Empty, selection), check);

            if (what is not null)
                return (selection.Key, what);
        }

        return null;
    }
}
