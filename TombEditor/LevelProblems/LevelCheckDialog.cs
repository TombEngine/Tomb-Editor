#nullable enable

using TombEditor.Features.Dialogs.Operation;
using TombEditor.Shell;
using TombLib.LevelData.Analysis;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.LevelProblems;

/// <summary>Checks the level for the user, with a window that shows the progress, can stop the checks and keeps the user from changing the level meanwhile, and shows what they found.</summary>
/// <param name="problems">The problems of the level.</param>
/// <param name="shell">The requests to the main window.</param>
/// <param name="localization">The texts of the program.</param>
internal sealed class LevelCheckDialog(ILevelProblemList problems, IShellCommands shell, ILocalizationService localization)
{
    /// <summary>Runs the checks. The window closes when they are done, and the panel of the problems comes forward.</summary>
    /// <param name="owner">The window that owns the progress window.</param>
    /// <returns>Whether the checks ran to their end.</returns>
    public bool Check(IWindowOwner? owner)
    {
        var operation = new OperationDialogWindowViewModel(localization["~TombEditor.LevelProblems.Running"], autoCloseWhenDone: true, noProgressBar: false, (progress, cancellation) =>
        {
            int started = 0;

            problems.Check(check => progress.ReportProgress(100.0f * started++ / problems.Checks.Count, Translate(check.Name)), cancellation);
        });

        DialogHost.Show(operation, owner);

        if (operation.DialogResult != true)
            return false;

        shell.ActivateDefaultControl("LevelProblems");
        return true;
    }

    private string Translate(FindingText text)
        => text.ToString(localization);
}
