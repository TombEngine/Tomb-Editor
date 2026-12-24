#nullable enable

using System;
using System.Linq;
using TombEditor.Commands;
using TombEditor.Commands.LevelBuild;
using TombEditor.Features.Dialogs.Operation;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.LevelBuild;

/// <summary>Builds the level of the editor for the user, with a window that shows the progress and keeps the user from changing the level meanwhile, and starts the game with it.</summary>
/// <param name="editor">The editor.</param>
/// <param name="owner">The window that owns the dialogs.</param>
internal sealed class LevelBuildDialogs(Editor editor, IWindowOwner? owner)
{
    /// <summary>Builds the level to the file that its settings name. What the level lacks for it is filled in first, as an undo step.</summary>
    /// <param name="closeWhenDone">Whether the window closes when the build succeeded; the user closes it otherwise.</param>
    /// <returns>Whether the level was built.</returns>
    public bool Build(bool closeWhenDone)
    {
        Level level = editor.Level;

        if (LevelBuildServices.GetBuildRefusal(level, out string path) is { } refusal)
        {
            editor.SendMessage(refusal, PopupType.Error);
            return false;
        }

        string[] filledIn = [];

        if (CommandRefusedException.ReportOn(editor, () => filledIn = LevelBuildServices.Prepare(editor)))
            return false;

        if (filledIn.Length > 0)
            editor.SendMessage(string.Join("\n", filledIn), PopupType.Info);

        var operation = new OperationDialogWindowViewModel("Build level", closeWhenDone, false, (progress, cancellation) =>
        {
            CompilerStatistics statistics = LevelCompilation.Compile(level, path, progress, cancellation);

            LevelBuildServices.RaiseCompleted(editor, statistics);

            // Compacts the memory of the compiler.
            GC.Collect();
        });

        DialogHost.Show(operation, owner);
        return operation.DialogResult == true;
    }

    /// <summary>Builds the level and starts the game with it.</summary>
    /// <param name="preview">Whether the build skips the steps that take long. The fast mode of the settings is off afterwards.</param>
    public void BuildAndPlay(bool preview)
    {
        if (!LaraStart.IsPlayable(editor.Level))
        {
            editor.SendMessage("No Lara found. Place Lara to play level.", PopupType.Error);
            return;
        }

        editor.Level.Settings.FastMode = preview;

        if (Build(true) && TombLauncher.TryLaunch(editor.Level.Settings) is { } error)
            editor.SendMessage(error + "\nGo to Tools -> Level Settings -> Game Paths to set a valid executable path.", PopupType.Error);

        editor.Level.Settings.FastMode = false;
    }
}
