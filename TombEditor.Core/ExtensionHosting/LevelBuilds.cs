using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Runs the work of the extensions before a build, tells them how it ended, and starts the builds that they ask for.
/// </summary>
/// <param name="notices">Calls the extensions.</param>
/// <param name="runs">Marks the work before a build, which may not change the level, or <see langword="null"/> when nothing asks for it.</param>
/// <param name="getCommands">Gets what runs the commands of the program for extensions, or <see langword="null"/> when they start no builds.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class LevelBuilds(ExtensionNotices notices, ExtensionRuns? runs = null, Func<IProgramCommands>? getCommands = null, IUiDispatcher? dispatcher = null)
{
    private const string BuildCommand = "BuildLevel";

    private readonly List<(string Extension, Func<LevelBuildRun, Task> Step)> _steps = [];

    // The command that builds the level takes it when it begins, on the UI thread.
    private LevelBuildRequest? _request;

    private event Func<BuiltLevel, Task>? Finished;

    private event Func<LevelBuildOutcome, Task>? Ended;

    /// <summary>
    /// Gets the builds as an extension knows them.
    /// </summary>
    /// <param name="extension">The name of the extension, which the log of a build shows.</param>
    /// <param name="extensionId">The id of the extension, to which the undo step of its builds belongs, or <see langword="null"/>.</param>
    /// <returns>The builds.</returns>
    public ILevelBuilds For(string extension, string? extensionId = null)
        => new ExtensionBuilds(this, extension, extensionId);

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
                // Away from this thread, so the user can end the build also when the extension keeps its thread or does not listen to the token.
                Task.Run(() => WorkAsync(step, run)).WaitAsync(cancellationToken).GetAwaiter().GetResult();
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
            finally
            {
                run.End();
            }

            if (run.IsStopped)
                stoppedBy.Add(extension);
        }

        if (stoppedBy.Count > 0)
            throw new InvalidOperationException("The build was stopped by " + string.Join(", ", stoppedBy.Distinct()) + ".");
    }

    /// <summary>
    /// Tells the extensions that a level was built, and waits for them on a thread that can wait.
    /// </summary>
    /// <param name="level">The level that was built.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public void AnnounceFinished(BuiltLevel level, CancellationToken cancellationToken = default)
        => notices.RaiseAsync(Finished, _ => level).WaitAsync(cancellationToken).GetAwaiter().GetResult();

    /// <summary>
    /// Begins to follow a build, on the UI thread.
    /// </summary>
    /// <param name="fileName">The full path of the level file for the game.</param>
    /// <param name="isPreview">Whether the program makes the fast build for a preview. An extension can ask for one too.</param>
    /// <returns>The log to give to <see cref="End"/>, which knows how to build.</returns>
    public LevelBuildLog Begin(string fileName, bool isPreview)
    {
        var log = new LevelBuildLog(fileName, isPreview || _request?.Options.IsPreview == true, _request);
        _request = null;

        return log;
    }

    /// <summary>
    /// Tells the extensions how a build ended, on the UI thread, once its window is closed. They hear of it in a turn after the one that ends the command.
    /// </summary>
    /// <param name="log">The build.</param>
    /// <param name="end">How it ended.</param>
    /// <param name="reason">Why it failed, or <see langword="null"/>.</param>
    public void End(LevelBuildLog log, BuildEnd end, string? reason = null)
    {
        LevelBuildOutcome outcome = log.Complete(end, reason);

        if (dispatcher is null)
            notices.Raise(Ended, outcome);
        else
            dispatcher.PostNotice(() => notices.Raise(Ended, outcome));
    }

    // It is the command of the user, so it asks the same and runs beside no other one.
    private async Task<LevelBuildOutcome> BuildAsync(string? extensionId, LevelBuildOptions options, IProgress<LevelBuildMessage>? progress, CancellationToken cancellationToken)
    {
        IProgramCommands commands = getCommands?.Invoke() ?? throw new InvalidOperationException("The program builds no levels.");
        var request = new LevelBuildRequest(progress, cancellationToken) { Options = options };

        if (cancellationToken.IsCancellationRequested)
            return new LevelBuildOutcome(BuildEnd.Cancelled);

        Task<CommandOutcome> run = await dispatcher.RunOnUiThreadAsync(() => RunAsync(commands, extensionId, request), CancellationToken.None).ConfigureAwait(false);
        CommandOutcome outcome = await run.ConfigureAwait(false);

        return request.Outcome ?? new LevelBuildOutcome(outcome.Kind is CommandOutcomeKind.Failed ? BuildEnd.Failed : BuildEnd.Refused) { Reason = outcome.Reason };
    }

    private async Task<CommandOutcome> RunAsync(IProgramCommands commands, string? extensionId, LevelBuildRequest request)
    {
        _request = request;

        try
        {
            return await (runs is null || extensionId is null ? RunCommandAsync() : runs.RunProgramCommandAsync(extensionId, RunCommandAsync));
        }
        finally
        {
            // The program was busy, so the next build of the user must not be taken for this one.
            if (_request == request)
                _request = null;
        }

        Task<CommandOutcome> RunCommandAsync()
            => commands.RunAsync(BuildCommand, cancellationToken: CancellationToken.None);
    }

    // The mark lasts as long as the step, which goes on when the user has ended the build and the level can be changed again.
    private async Task WorkAsync(Func<LevelBuildRun, Task> step, LevelBuildRun run)
    {
        using ExtensionRun? mark = runs?.BeginReadOnly("Work before a build");

        await step(run);
    }

    private sealed class ExtensionBuilds(LevelBuilds builds, string extension, string? extensionId) : ILevelBuilds
    {
        public event Func<BuiltLevel, Task> Finished
        {
            add => builds.Finished += value;
            remove => builds.Finished -= value;
        }

        public event Func<LevelBuildOutcome, Task> Ended
        {
            add => builds.Ended += value;
            remove => builds.Ended -= value;
        }

        public Task<LevelBuildOutcome> BuildAsync(IProgress<LevelBuildMessage>? progress = null, CancellationToken cancellationToken = default)
            => BuildAsync(new LevelBuildOptions(), progress, cancellationToken);

        public Task<LevelBuildOutcome> BuildAsync(LevelBuildOptions options, IProgress<LevelBuildMessage>? progress = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(options);

            return builds.BuildAsync(extensionId, options, progress, cancellationToken);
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
        private volatile bool _isEnded;

        public bool IsStopped { get; private set; }

        public override string FileName => fileName;

        public override bool IsPreview => isPreview;

        public override CancellationToken CancellationToken => cancellationToken;

        /// <summary>Cuts off a step that goes on after the build has stopped waiting for it.</summary>
        public void End()
            => _isEnded = true;

        public override void Report(string text, MessageKind kind = MessageKind.Information)
        {
            if (_isEnded)
                return;

            string line = $"{extension}: {text}";

            if (kind is MessageKind.Information)
                progress.ReportInfo(line);
            else
                progress.ReportWarn(line);
        }

        public override void Stop(string reason)
        {
            if (_isEnded)
                return;

            IsStopped = true;
            Report(reason, MessageKind.Error);
        }
    }
}
