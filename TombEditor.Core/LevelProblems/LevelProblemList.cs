using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.LevelProblems;

/// <summary>The problems of the level of one level session (<see cref="ILevelProblemList"/>).</summary>
/// <remarks>
/// The check of the way through the level (<see cref="PlayabilityCheck"/>) is not among the checks: it does not know every way in which Lara can move, so it can call a level that can be finished impossible.
/// </remarks>
public sealed class LevelProblemList : ILevelProblemList, IDisposable
{
    private static readonly ILevelCheck[] s_checks = [.. LevelChecks.All.Where(static check => check is not PlayabilityCheck)];

    private readonly LevelSession _session;
    private readonly ILevelDocument _document;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    private int _changes;
    private int _changesBeforeRun;
    private volatile bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="LevelProblemList"/> class, with a level that was not checked yet.</summary>
    /// <param name="session">The level session, whose level is checked.</param>
    /// <param name="document">The document of the session, which tells when the level changes.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the list are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which they are announced; without one, they are announced on the thread of the change.</param>
    public LevelProblemList(LevelSession session, ILevelDocument document, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _document = document;
        _messenger = messenger;
        _dispatcher = dispatcher;

        _document.Changed += HandleChange;
    }

    /// <inheritdoc/>
    public IReadOnlyList<ILevelCheck> Checks => s_checks;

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
        _document.Changed -= HandleChange;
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
