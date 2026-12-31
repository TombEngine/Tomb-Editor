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
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Compilers;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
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
    /// <returns>How it ended.</returns>
    public CommandEnd Build(bool closeWhenDone, IWindowOwner? owner)
    {
        Level level = session.Level;

        if (LevelBuildServices.GetBuildRefusal(level, out string path) is { } refusal)
        {
            notifications.Refuse(refusal, PopupType.Error);

            return CommandEnd.NotPossible(refusal);
        }

        string[] filledIn = [];

        CommandEnd prepared = CommandRefusedException.Run(notifications, () => filledIn = LevelBuildServices.Prepare(level, history));

        if (!prepared.IsDone)
            return prepared;

        if (filledIn.Length > 0)
            notifications.NotifyOrClear(string.Join("\n", filledIn), PopupType.Info);

        LevelBuildLog log = builds.Begin(path, level.Settings.FastMode);

        var operation = new OperationDialogWindowViewModel("Build level", closeWhenDone || log.IsRequested, false, (window, cancellation) =>
        {
            IProgressReporter progress = log.Follow(window);

            builds.RunSteps(path, log.IsPreview, progress, cancellation);

            CompilerStatistics numbers = LevelCompilation.Compile(level, path, progress, cancellation);

            LevelBuildServices.RaiseCompleted(statistics, numbers);
            builds.AnnounceFinished(new BuiltLevel(path, log.IsPreview), cancellation);

            // Compacts the memory of the compiler.
            GC.Collect();
        }, cancellationToken: log.CancellationToken, closesWhenFailed: log.ClosesWhenFailed);

        // The compiler asks the settings of the level.
        bool wasFast = level.Settings.FastMode;

        level.Settings.FastMode = log.IsPreview;

        try
        {
            DialogHost.Show(operation, owner);
        }
        finally
        {
            level.Settings.FastMode = wasFast;
        }

        // The user can also close the window with its own button after the level was built.
        CommandEnd end = operation.State is OperationState.Succeeded ? CommandEnd.Done : operation.GetEnd();

        switch (operation.State)
        {
            case OperationState.Succeeded:
                builds.End(log, BuildEnd.Done);
                break;

            case OperationState.Failed:
                builds.End(log, BuildEnd.Failed, end.Reason);
                break;

            default:
                builds.End(log, BuildEnd.Cancelled);
                break;
        }

        return end;
    }

    /// <summary>Builds the level and starts the game with it.</summary>
    /// <param name="preview">Whether the build skips the steps that take long. The fast mode of the settings is off afterwards.</param>
    /// <param name="owner">The window that owns the progress window.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd BuildAndPlay(bool preview, IWindowOwner? owner)
    {
        if (!LaraStart.IsPlayable(session.Level))
        {
            const string message = "No Lara found. Place Lara to play level.";

            notifications.Refuse(message, PopupType.Error);

            return CommandEnd.NotPossible(message);
        }

        session.Level.Settings.FastMode = preview;

        CommandEnd end = Build(true, owner);

        if (end.IsDone && TombLauncher.TryLaunch(session.Level.Settings) is { } error)
        {
            string message = error + "\nGo to Tools -> Level Settings -> Game Paths to set a valid executable path.";

            notifications.NotifyOrClear(message, PopupType.Error);
            end = CommandEnd.Failed(message);
        }

        session.Level.Settings.FastMode = false;

        return end;
    }
}
