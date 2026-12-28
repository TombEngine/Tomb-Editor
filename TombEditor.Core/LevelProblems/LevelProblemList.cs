using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Workbench.Threading;

namespace TombEditor.LevelProblems;

/// <summary>The problems of the level of one level session (<see cref="ILevelProblemList"/>).</summary>
public sealed class LevelProblemList : ILevelProblemList, IDisposable
{
    private readonly LevelSession _session;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    private int _changes;
    private int _changesBeforeRun;
    private volatile bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemList"/> class, with a level that was not checked yet.</summary>
    /// <param name="session">The level session, whose level is checked.</param>
    /// <param name="checks">The checks that a run makes, in their order.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard and those of the list are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which they are announced; without one, they are announced on the thread of the change.</param>
    public LevelProblemList(LevelSession session, IEnumerable<ILevelCheck> checks, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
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

        if (IsOutdated && !wasOutdated)
            _dispatcher.RunOnUiThread(Announce);
    }

    private void Announce()
    {
        if (!_isDisposed)
            _messenger.Send(new LevelProblemsChangedMessage());
    }
}
