using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Checks the reason of every command that is skipped because it opens a dialog: each is run under the window guard, and must try to create a window or hit
/// the dialog detector of the runner. A command that does not is wrongly skipped and has to be covered or get a true reason.
/// </summary>
[TestClass]
[DoNotParallelize]
public class DialogSkippedCommandTests
{
    /// <summary>Gets the commands that are skipped for opening a dialog.</summary>
    public static IEnumerable<object[]> Commands
        => SkippedCommands.All.Where(pair => pair.Value.Category == SkipCategory.Dialog).Select(pair => new object[] { pair.Key }).OrderBy(item => (string)item[0], StringComparer.Ordinal);

    [TestMethod]
    [DynamicData(nameof(Commands), DynamicDataSourceType.Property)]
    public void ACommandThatIsSkippedForADialogOpensOne(string command)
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
            string[] refused = CommandRunner.Run(new CommandCase(command, string.Empty, selection), execution => execution.RefusedWindows);

            if (refused.Length > 0)
                return;
        }

        Assert.Fail($"The command {command} is skipped for opening a dialog ({SkippedCommands.All[command].Reason}), but it opened no window under any of {selections.Length} selections. Cover it or give it a true reason.");
    }
}
