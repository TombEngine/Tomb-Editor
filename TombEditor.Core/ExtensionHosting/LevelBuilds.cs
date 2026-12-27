using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Runs the work of the extensions before a build, and tells them when a level was built.
/// </summary>
/// <param name="notices">Calls the extensions.</param>
public sealed class LevelBuilds(ExtensionNotices notices)
{
    private readonly List<(string Extension, Func<LevelBuildRun, Task> Step)> _steps = [];

    private event Action<BuiltLevel>? Finished;

    /// <summary>
    /// Gets the builds as an extension knows them.
    /// </summary>
    /// <param name="extension">The name of the extension, which the log of a build shows.</param>
    /// <returns>The builds.</returns>
    public ILevelBuilds For(string extension)
        => new ExtensionBuilds(this, extension);

    /// <summary>
    /// Runs the steps of the extensions one after the other, on a thread that can wait.
    /// </summary>
    /// <param name="fileName">The full path of the level file for the game.</param>
    /// <param name="isPreview">Whether it is the fast build for a preview.</param>
    /// <param name="progress">Gets the lines of the log.</param>
    /// <param name="cancellationToken">Ends the build.</param>
    /// <exception cref="InvalidOperationException">An extension stopped the build. The reasons are in the log.</exception>
    public void RunSteps(string fileName, bool isPreview, IProgressReporter progress, CancellationToken cancellationToken)
    {
        (string Extension, Func<LevelBuildRun, Task> Step)[] steps;

        lock (_steps)
            steps = [.. _steps.Where(static step => ExtensionNotices.Counts(step.Step))];

        var stoppedBy = new List<string>();

        foreach ((string extension, Func<LevelBuildRun, Task> step) in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var run = new Run(extension, fileName, isPreview, progress, cancellationToken);

            try
            {
                // The user can end the build also when the extension does not listen to the token.
                step(run).WaitAsync(cancellationToken).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // A faulty extension must not keep the user from building the level.
                progress.ReportWarn($"{extension} failed before the build: {exception.Message}");
            }

            if (run.IsStopped)
                stoppedBy.Add(extension);
        }

        if (stoppedBy.Count > 0)
            throw new InvalidOperationException("The build was stopped by " + string.Join(", ", stoppedBy.Distinct()) + ".");
    }

    /// <summary>
    /// Tells the extensions that a level was built, and waits for them.
    /// </summary>
    /// <param name="level">The level that was built.</param>
    public void AnnounceFinished(BuiltLevel level)
        => notices.Raise(Finished, handler => handler(level));

    private sealed class ExtensionBuilds(LevelBuilds builds, string extension) : ILevelBuilds
    {
        public event Action<BuiltLevel> Finished
        {
            add => builds.Finished += value;
            remove => builds.Finished -= value;
        }

        public void AddStep(Func<LevelBuildRun, Task> step)
        {
            ArgumentNullException.ThrowIfNull(step);

            lock (builds._steps)
                builds._steps.Add((extension, step));
        }
    }

    private sealed class Run(string extension, string fileName, bool isPreview, IProgressReporter progress, CancellationToken cancellationToken) : LevelBuildRun
    {
        public bool IsStopped { get; private set; }

        public override string FileName => fileName;

        public override bool IsPreview => isPreview;

        public override CancellationToken CancellationToken => cancellationToken;

        public override void Report(string text, MessageKind kind = MessageKind.Information)
        {
            string line = $"{extension}: {text}";

            if (kind is MessageKind.Information)
                progress.ReportInfo(line);
            else
                progress.ReportWarn(line);
        }

        public override void Stop(string reason)
        {
            IsStopped = true;
            Report(reason, MessageKind.Error);
        }
    }
}
