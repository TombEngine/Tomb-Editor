using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Workbench.Threading;

namespace TombEditor.LevelProblems;

/// <summary>The problems of the level of one level session (<see cref="ILevelProblemList"/>).</summary>
public sealed class LevelProblemList : ILevelProblemList, IDisposable
{
    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    private int _changes;
    private int _changesBeforeRun;
    private bool _isIgnoring;
    private volatile bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemList"/> class, with a level that was not checked yet.</summary>
    /// <param name="session">The level session, whose level is checked.</param>
    /// <param name="document">The document of the level, which is marked as changed when a message is ignored.</param>
    /// <param name="checks">The checks that a run makes, in their order.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard and those of the list are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which they are announced; without one, they are announced on the thread of the change.</param>
    public LevelProblemList(LevelSession session, ILevelDocument document, IEnumerable<ILevelCheck> checks, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _document = document;
        _messenger = messenger;
        Checks = [.. checks];
        _dispatcher = dispatcher;

        _messenger.RegisterInSession<LevelProblemList, LevelChangedMessage>(this, session, static (list, _) => list.HandleChange());
    }

    /// <inheritdoc/>
    public IReadOnlyList<ILevelCheck> Checks { get; }

    /// <inheritdoc/>
    public IReadOnlyList<LevelFinding>? Findings { get; private set; }

    /// <inheritdoc/>
    public bool IsOutdated => Findings is not null && Volatile.Read(ref _changes) != _changesBeforeRun;

    /// <inheritdoc/>
    public void Check(Action<ILevelCheck>? starting = null, CancellationToken cancellation = default)
    {
        int changes = Volatile.Read(ref _changes);
        IReadOnlyList<LevelFinding> findings = LevelChecks.Run(_session.Level, Checks, starting, cancellation);

        _dispatcher.RunOnUiThread(() =>
        {
            if (_isDisposed)
                return;

            Findings = findings;
            _changesBeforeRun = changes;
            _messenger.Send(new LevelProblemsChangedMessage());
        });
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

        int changesSinceRun = Volatile.Read(ref _changes) - _changesBeforeRun;

        _isIgnoring = true;

        try
        {
            _document.MarkChanged();
        }
        finally
        {
            _isIgnoring = false;
            _changesBeforeRun = Volatile.Read(ref _changes) - changesSinceRun;
        }

        Announce();
    }

    /// <summary>Ends the list with its session: it sends nothing more.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
    }

    // A drag changes the level many times a second, so only the change that makes the list outdated is announced.
    private void HandleChange()
    {
        bool wasOutdated = IsOutdated;

        Interlocked.Increment(ref _changes);

        if (IsOutdated && !wasOutdated && !_isIgnoring)
            _dispatcher.RunOnUiThread(Announce);
    }

    private void Announce()
    {
        if (!_isDisposed)
            _messenger.Send(new LevelProblemsChangedMessage());
    }
}
