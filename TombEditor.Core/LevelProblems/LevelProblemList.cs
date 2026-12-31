using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Workbench.Threading;

namespace TombEditor.LevelProblems;

/// <summary>The problems of the level of one level session (<see cref="ILevelProblemList"/>).</summary>
/// <remarks>
/// The checks read the open level while the user can change it. An edit first changes the level and then sends <see cref="LevelChangedMessage"/>, both in one go on the UI thread, so a check can find nonsense or throw before the message
/// comes. That is why the list goes to the UI thread after each check and looks whether the level changed, before it believes what the check found or calls it failed.
/// </remarks>
public sealed class LevelProblemList : ILevelProblemList, IDisposable
{
    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly TimeProvider _time;
    private readonly ILevelCheckSource[] _sources;

    private int _changes;
    private int _changesBeforeRun;
    private volatile bool _isDisposed;
    private volatile CheckRun? _run;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemList"/> class, with a level that was not checked yet.</summary>
    /// <param name="session">The level session, whose level is checked.</param>
    /// <param name="document">The document of the level, which is marked as changed when a message is ignored.</param>
    /// <param name="sources">What runs the checks, in the order of a run.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard and those of the list are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which they are announced; without one, they are announced on the thread of the change.</param>
    /// <param name="time">The clock, or <see langword="null"/> for the one of the system.</param>
    public LevelProblemList(LevelSession session, ILevelDocument document, IEnumerable<ILevelCheckSource> sources, IMessenger messenger, IUiDispatcher? dispatcher = null, TimeProvider? time = null)
    {
        _session = session;
        _document = document;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _time = time ?? TimeProvider.System;
        _sources = [.. sources];

        _messenger.RegisterInSession<LevelProblemList, LevelChangedMessage>(this, session, static (list, change) => list.HandleChange(change));
    }

    /// <inheritdoc/>
    public IReadOnlyList<LevelCheckEntry> Checks => [.. _sources.SelectMany(static source => source.Checks)];

    /// <inheritdoc/>
    public IReadOnlyList<LevelFinding>? Findings { get; private set; }

    /// <inheritdoc/>
    public bool IsOutdated => Findings is not null && Volatile.Read(ref _changes) != _changesBeforeRun;

    /// <inheritdoc/>
    public LevelCheckState? Running
        => _run is { Number: > 0 } run ? new LevelCheckState(run.Checks[run.Number - 1].Check, run.Number, run.Checks.Length, run.Progress, _time.GetElapsedTime(run.StartedAt)) : null;

    /// <inheritdoc/>
    public LevelCheckEnd? LastEnd { get; private set; }

    /// <inheritdoc/>
    public async Task<LevelCheckEnd> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await await _dispatcher.RunOnUiThreadAsync(() => Begin(cancellationToken), CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The UI thread ended, and the program with it.
            return LevelCheckEnd.NothingOpen;
        }
    }

    /// <inheritdoc/>
    public void Stop()
    {
        if (_run is { } run)
            End(run, LevelCheckEnd.Stopped);
    }

    private Task<LevelCheckEnd> Begin(CancellationToken cancellationToken)
    {
        if (_isDisposed)
            return Task.FromResult(LevelCheckEnd.NothingOpen);

        if (_run is not null)
            return Task.FromResult(LevelCheckEnd.Busy);

        var run = new CheckRun([.. _sources.SelectMany(static source => source.Checks, static (source, check) => (source, check))], Volatile.Read(ref _changes), _time.GetTimestamp());
        _run = run;
        LastEnd = null;

        return RunAsync(run, cancellationToken);
    }

    private async Task<LevelCheckEnd> RunAsync(CheckRun run, CancellationToken cancellationToken)
    {
        using CancellationTokenRegistration outer = cancellationToken.Register(run.Cancel);
        List<LevelFinding> findings = [];

        while (await _dispatcher.RunOnUiThreadAsync(() => GoOn(run, findings), CancellationToken.None).ConfigureAwait(false))
        {
            (ILevelCheckSource source, LevelCheckEntry check) = run.Checks[run.Number - 1];

            try
            {
                // A check that goes on a little after a stop holds nobody up.
                findings.AddRange(await source.RunAsync(check, run.CreateProgress(), run.Token).WaitAsync(run.Token).ConfigureAwait(false));
            }
            catch (Exception exception)
            {
                findings.Add(LevelChecks.FailureOf(check.Id, exception));
            }
        }

        return run.End;
    }

    // Goes on with the next check, or takes over the findings after the last one. Answers whether there is more to do.
    private bool GoOn(CheckRun run, List<LevelFinding> findings)
    {
        if (_run != run)
            return false;

        if (Volatile.Read(ref _changes) != run.Changes)
        {
            End(run, LevelCheckEnd.Changed);
            return false;
        }

        if (run.Token.IsCancellationRequested)
        {
            End(run, LevelCheckEnd.Stopped);
            return false;
        }

        if (run.Number < run.Checks.Length)
        {
            run.GoTo(run.Number + 1);

            if (run.Number == 1)
                Announce();

            return true;
        }

        Findings = LevelChecks.InOrder(findings);
        _changesBeforeRun = run.Changes;
        End(run, LevelCheckEnd.Done);
        return false;
    }

    private void End(CheckRun run, LevelCheckEnd end)
    {
        if (_run != run)
            return;

        run.End = end;
        _run = null;
        LastEnd = end;
        run.Cancel();
        Announce();
    }

    /// <inheritdoc/>
    public IgnoredFinding? FindIgnored(LevelFinding finding)
    {
        if (finding.Id is not { } id)
            return null;

        // A problem in several rooms comes back with the first room that does not ignore it.
        if (finding.Room is { } room && room.IgnoredFindings.TryGetValue(id, out string? note) && finding.OtherRooms.All(other => other.IgnoredFindings.ContainsKey(id)))
            return new IgnoredFinding(InRoom: true, note);

        return _session.Level.Settings.IgnoredFindings.TryGetValue(id, out note) ? new IgnoredFinding(InRoom: false, note) : null;
    }

    /// <inheritdoc/>
    public void SetIgnored(IgnoredFindingsState state)
    {
        _session.Level.Settings.IgnoredFindings = state.Level;

        foreach ((Room room, var ignored) in state.Rooms)
            room.IgnoredFindings = ignored;

        _document.MarkChoiceChanged();
        Announce();
    }

    /// <summary>Ends the list with its session: it stops the checks and sends nothing more.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);

        if (_run is { } run)
            End(run, LevelCheckEnd.NothingOpen);
    }

    // A drag changes the level many times a second, so only the change that makes the list outdated or ends a run is announced.
    private void HandleChange(LevelChangedMessage change)
    {
        // No check looks at these.
        if (change.IsChoice)
            return;

        bool wasOutdated = IsOutdated;

        Interlocked.Increment(ref _changes);

        if (_run is { } run)
            _dispatcher.RunOnUiThread(() => End(run, LevelCheckEnd.Changed));
        else if (IsOutdated && !wasOutdated)
            _dispatcher.RunOnUiThread(Announce);
    }

    private void Announce()
    {
        if (!_isDisposed)
            _messenger.Send(new LevelProblemsChangedMessage());
    }

    /// <summary>One run of the checks.</summary>
    /// <param name="checks">The checks, each with what runs it.</param>
    /// <param name="changes">The number of changes of the level before it.</param>
    /// <param name="startedAt">When it began.</param>
    private sealed class CheckRun((ILevelCheckSource Source, LevelCheckEntry Check)[] checks, int changes, long startedAt)
    {
        // It has no timer and gives out no handle, so it needs no end. A check that still goes on after a stop may ask it.
        private readonly CancellationTokenSource _stop = new();
        private volatile CheckProgress? _progress;

        public (ILevelCheckSource Source, LevelCheckEntry Check)[] Checks => checks;

        public int Changes => changes;

        public long StartedAt => startedAt;

        /// <summary>Gets which check runs, from 1.</summary>
        public int Number { get; private set; }

        public LevelCheckEnd End { get; set; }

        public string? Progress => _progress?.Text;

        public CancellationToken Token => _stop.Token;

        public void GoTo(int number)
        {
            Number = number;
            _progress = null;
        }

        /// <summary>Makes what the next check reports to. What the one before still says goes nowhere.</summary>
        public IProgress<string> CreateProgress()
            => _progress = new CheckProgress();

        // What waits for the token goes on elsewhere, and not within the edit that stops the run.
        public void Cancel()
            => _ = _stop.CancelAsync();
    }

    private sealed class CheckProgress : IProgress<string>
    {
        private volatile string? _text;

        public string? Text => _text;

        public void Report(string value)
            => _text = value;
    }
}
