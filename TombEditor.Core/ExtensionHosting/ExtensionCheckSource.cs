using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.Workbench.Threading;
using LevelFinding = TombLib.LevelData.Analysis.Checks.LevelFinding;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Runs the level checks of the extensions for the list of the problems, in the background and each as something that may only read.
/// </summary>
/// <remarks>
/// A check reads copies that the UI thread makes, so it never sees a level that is half changed. What it does wrong is one warning in the list and an entry in the log, and the next check runs: it throws, it finds nonsense, or it
/// gives no sign of life for too long. Its code cannot be ended from outside, so one that goes on is left alone, and is not started again until it has ended.
/// </remarks>
/// <param name="session">The level session, whose level is checked.</param>
/// <param name="checks">The checks.</param>
/// <param name="ids">Knows the rooms and objects that the findings name.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
/// <param name="runs">Marks the work of a check, which may not change the level, or <see langword="null"/> when nothing asks for it.</param>
/// <param name="logs">Takes the failures, or <see langword="null"/>.</param>
public sealed class ExtensionCheckSource(LevelSession session, AddedLevelChecks checks, LevelIds ids, IUiDispatcher? dispatcher = null, ExtensionRuns? runs = null, ExtensionLogs? logs = null)
    : ILevelCheckSource
{
    /// <summary>The most findings of one check that are listed.</summary>
    public const int MaxFindings = 1000;

    /// <inheritdoc/>
    public IReadOnlyList<LevelCheckEntry> Checks => [.. checks.GetAll().Select(static check => check.Entry)];

    /// <summary>Gets the time without a report of progress after which a check counts as failed.</summary>
    internal TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets the time that a check has to end an earlier run that was stopped, before the next one begins.</summary>
    internal TimeSpan Grace { get; init; } = TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<LevelFinding>> RunAsync(LevelCheckEntry check, IProgress<string> progress, CancellationToken cancellationToken)
    {
        AddedLevelCheck added = checks.GetAll().Single(item => item.Entry.Id == check.Id);

        if (!added.LastRun.IsCompleted)
            await Task.WhenAny(added.LastRun, Task.Delay(Grace, cancellationToken)).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        if (!added.LastRun.IsCompleted)
            return [LevelChecks.FailureOf(check.Id, AddedCheckTexts.StillRunning)];

        // It has no timer and gives out no handle, so it needs no end. A check that goes on may still ask it.
        var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var signs = new SignsOfLife(progress);
        Task<FoundProblems> run = Start(added, new LevelCheckRun { CancellationToken = stop.Token, Progress = signs });

        try
        {
            while (!run.IsCompleted)
            {
                TimeSpan left = Patience - signs.Silence;

                if (left <= TimeSpan.Zero)
                {
                    _ = stop.CancelAsync();
                    Log(check, "did not end", null);

                    return [LevelChecks.FailureOf(check.Id, AddedCheckTexts.DidNotEnd((int)Patience.TotalSeconds))];
                }

                await Task.WhenAny(run, Task.Delay(left, cancellationToken)).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            FoundProblems found = await run.ConfigureAwait(false);

            return await dispatcher.RunOnUiThreadAsync(() => found.ToFindings(check.Id, session.Level, ids), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An edit that stops the run can have come between, and then the check did nothing wrong.
            await dispatcher.RunOnUiThreadAsync(static () => true, CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Log(check, "failed", exception);

            return [LevelChecks.FailureOf(check.Id, SingleLineText.Fit($"{exception.GetType().Name}: {exception.Message}", FoundProblems.MaxTextLength))];
        }
    }

    // What starts the run can be a command of an extension, and the check does not belong to that one.
    private Task<FoundProblems> Start(AddedLevelCheck check, LevelCheckRun run)
    {
        Task<FoundProblems> work = Task.FromResult(FoundProblems.None);

        if (runs is null)
            Begin();
        else
            runs.CallOutside(Begin);

        check.LastRun = work;

        // Nobody asks how a check ended that nobody waits for.
        _ = work.ContinueWith(static ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);

        return work;

        void Begin()
            => work = Launch(runs, check, run);
    }

    // A check that never ends must not keep a closed level in memory, so nothing that runs on knows this source and its session.
    private static Task<FoundProblems> Launch(ExtensionRuns? runs, AddedLevelCheck check, LevelCheckRun run)
        => Task.Run(() => FindAsync(runs, check, run));

    private static async Task<FoundProblems> FindAsync(ExtensionRuns? runs, AddedLevelCheck check, LevelCheckRun run)
    {
        using ExtensionRun? mark = runs?.BeginReadOnly(check.Check.Title);

        // The list can be one that makes its items when it is asked, so it is read here and not on the UI thread.
        return FoundProblems.Read(await check.Check.FindAsync(run), MaxFindings);
    }

    private void Log(LevelCheckEntry check, string what, Exception? exception)
    {
        if (check.Extension is { } extension)
            logs?.For(extension).Fail($"The level check \"{check.Name}\" {what}.", exception);
    }

    private sealed class SignsOfLife(IProgress<string> progress) : IProgress<CommandProgress>
    {
        private const int MaxLength = 80;

        private long _last = Environment.TickCount64;

        public TimeSpan Silence => TimeSpan.FromMilliseconds(Environment.TickCount64 - Interlocked.Read(ref _last));

        public void Report(CommandProgress value)
        {
            Interlocked.Exchange(ref _last, Environment.TickCount64);

            string text = SingleLineText.Fit(value.Text ?? string.Empty, MaxLength);

            if (value.Share is { } share && double.IsFinite(share))
                text = string.Create(CultureInfo.InvariantCulture, $"{text} {Math.Clamp(share, 0.0, 1.0) * 100.0:0} %").TrimStart();

            // A mere sign of life leaves the text before it where it is.
            if (!string.IsNullOrWhiteSpace(text))
                progress.Report(text);
        }
    }
}
