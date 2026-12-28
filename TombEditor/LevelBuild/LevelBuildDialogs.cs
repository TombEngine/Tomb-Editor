#nullable enable

using System;
using TombEditor.Commands;
using TombEditor.Commands.LevelBuild;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.Operation;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Statistics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.LevelBuild;

/// <summary>Builds the level for the user, with a window that shows the progress and keeps the user from changing the level meanwhile, and starts the game with it.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="statistics">The numbers of the level, which take those of a build.</param>
/// <param name="builds">Runs the work of the extensions before a build and tells them of it.</param>
/// <param name="notifications">Shows messages to the user.</param>
internal sealed class LevelBuildDialogs(LevelSession session, EditorUndoManager history, ILevelStatistics statistics, LevelBuilds builds, INotificationService notifications)
{
    /// <summary>Builds the level to the file that its settings name. What the level lacks for it is filled in first, as an undo step.</summary>
    /// <param name="closeWhenDone">Whether the window closes when the build succeeded; the user closes it otherwise.</param>
    /// <param name="owner">The window that owns the progress window.</param>
    /// <returns>Whether the level was built.</returns>
    public bool Build(bool closeWhenDone, IWindowOwner? owner)
    {
        Level level = session.Level;

        if (LevelBuildServices.GetBuildRefusal(level, out string path) is { } refusal)
        {
            notifications.NotifyOrClear(refusal, PopupType.Error);
            return false;
        }

        string[] filledIn = [];

        if (CommandRefusedException.ReportOn(notifications, () => filledIn = LevelBuildServices.Prepare(level, history)))
            return false;

        if (filledIn.Length > 0)
            notifications.NotifyOrClear(string.Join("\n", filledIn), PopupType.Info);

        var operation = new OperationDialogWindowViewModel("Build level", closeWhenDone, false, (progress, cancellation) =>
        {
            builds.RunSteps(path, level.Settings.FastMode, progress, cancellation);

            CompilerStatistics numbers = LevelCompilation.Compile(level, path, progress, cancellation);

            LevelBuildServices.RaiseCompleted(statistics, numbers);
            builds.AnnounceFinished(new BuiltLevel(path, level.Settings.FastMode), cancellation);

            // Compacts the memory of the compiler.
            GC.Collect();
        });

        DialogHost.Show(operation, owner);
        return operation.DialogResult == true;
    }

    /// <summary>Builds the level and starts the game with it.</summary>
    /// <param name="preview">Whether the build skips the steps that take long. The fast mode of the settings is off afterwards.</param>
    /// <param name="owner">The window that owns the progress window.</param>
    public void BuildAndPlay(bool preview, IWindowOwner? owner)
    {
        if (!LaraStart.IsPlayable(session.Level))
        {
            notifications.NotifyOrClear("No Lara found. Place Lara to play level.", PopupType.Error);
            return;
        }

        session.Level.Settings.FastMode = preview;

        if (Build(true, owner) && TombLauncher.TryLaunch(session.Level.Settings) is { } error)
            notifications.NotifyOrClear(error + "\nGo to Tools -> Level Settings -> Game Paths to set a valid executable path.", PopupType.Error);

        session.Level.Settings.FastMode = false;
    }
}
