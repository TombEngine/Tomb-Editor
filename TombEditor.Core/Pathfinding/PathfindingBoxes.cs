using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData.Compilers.Pathfinding.Preview;

namespace TombEditor.Pathfinding;

/// <summary>
/// Makes the pathfinding boxes of the level of one session for everybody who asks, and keeps those that were made last. Who asks while they are being made for the same state of the level waits for the same work.
/// </summary>
/// <remarks>
/// What the boxes are made from is copied on the UI thread, where every question comes from. After an edit that the boxes do not depend on, the kept ones are found to be the right ones without a new build.
/// </remarks>
public sealed class PathfindingBoxes : IDisposable
{
    private readonly LevelSession _session;
    private readonly IMessenger _messenger;

    private int _changes;
    private int _keptAt;
    private PathfindingPreview? _kept;
    private BoxBuild? _build;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="PathfindingBoxes"/> class.</summary>
    /// <param name="session">The level session.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard.</param>
    public PathfindingBoxes(LevelSession session, IMessenger messenger)
    {
        _session = session;
        _messenger = messenger;

        // New settings are told of before the change of the level.
        messenger.RegisterInSession<PathfindingBoxes, LevelChangedMessage>(this, session, static (boxes, change) => boxes._changes += change.IsChoice ? 0 : 1);
        messenger.RegisterInSession<PathfindingBoxes, LevelSettingsAppliedMessage>(this, session, static (boxes, _) => boxes._changes++);
    }

    /// <summary>Asks for the boxes of the level as it is now, on the UI thread.</summary>
    /// <param name="cancellationToken">Ends the wait, and the work when nobody else waits for it.</param>
    /// <returns>The answers, which come later.</returns>
    public PathfindingBoxesAnswer Ask(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (_kept is not null && _keptAt == _changes)
            return new PathfindingBoxesAnswer(_changes, Task.FromResult<PathfindingPreview?>(_kept), Task.FromResult(_kept));

        if (_build is { } build && build.Changes == _changes && build.TryJoin(cancellationToken) is { } joined)
            return joined;

        build = new BoxBuild(PathfindingSnapshot.Take(_session.Level), _kept, _changes);
        PathfindingBoxesAnswer answer = build.TryJoin(cancellationToken)!;
        _build = build;
        _ = KeepAsync(build);

        return answer;
    }

    /// <summary>Tells whether an answer is about the level as it is now, on the UI thread.</summary>
    /// <param name="answer">The answer.</param>
    /// <returns><see langword="false"/> when the level was changed since the boxes were asked for, whether or not the change matters for them.</returns>
    public bool IsCurrent(PathfindingBoxesAnswer answer)
        => answer.Changes == _changes;

    /// <summary>Ends the work with the session.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
        _build?.Stop();
        _build = null;
        _kept = null;
    }

    // Goes on on the UI thread. Whoever waits hears of a failure.
    private async Task KeepAsync(BoxBuild build)
    {
        PathfindingPreview boxes;

        try
        {
            boxes = await build.Boxes;
        }
        catch (Exception)
        {
            return;
        }
        finally
        {
            if (_build == build)
                _build = null;
        }

        if (_isDisposed || build.Changes < _keptAt)
            return;

        _kept = boxes;
        _keptAt = build.Changes;
    }

    /// <summary>Boxes that are being made for one state of the level.</summary>
    private sealed class BoxBuild
    {
        private readonly object _lock = new();

        // It has no timer and gives out no handle, so it needs no end.
        private readonly CancellationTokenSource _stop = new();
        private readonly Task<PathfindingPreview?> _unchanged;
        private int _waiting;

        public BoxBuild(PathfindingSnapshot snapshot, PathfindingPreview? kept, int changes)
        {
            Changes = changes;
            _unchanged = Task.Run(() => kept is not null && snapshot.HasBoxesOf(kept) ? kept : null, _stop.Token);
            Boxes = Task.Run(async () => await _unchanged.ConfigureAwait(false) ?? snapshot.Build(cancellationToken: _stop.Token), _stop.Token);
        }

        public int Changes { get; }

        public Task<PathfindingPreview> Boxes { get; }

        /// <summary>Lets one more wait for the boxes, unless the work was stopped.</summary>
        public PathfindingBoxesAnswer? TryJoin(CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                if (_stop.IsCancellationRequested)
                    return null;

                _waiting++;
            }

            CancellationTokenRegistration leave = cancellationToken.Register(Leave);

            // It also looks at a failure that nobody waits for.
            _ = Boxes.ContinueWith(ended =>
            {
                _ = ended.Exception;
                leave.Dispose();
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            return new PathfindingBoxesAnswer(Changes, _unchanged.WaitAsync(cancellationToken), Boxes.WaitAsync(cancellationToken));
        }

        // What waits for the token goes on elsewhere.
        public void Stop()
            => _ = _stop.CancelAsync();

        private void Leave()
        {
            lock (_lock)
            {
                if (--_waiting == 0)
                    Stop();
            }
        }
    }
}

/// <summary>What <see cref="PathfindingBoxes.Ask"/> answers.</summary>
/// <param name="Changes">How often the level had changed when the boxes were asked for.</param>
/// <param name="Unchanged">Ends soon: with the boxes that were made before when they are still the right ones, or with <see langword="null"/> when new ones are being made.</param>
/// <param name="Boxes">Ends with the boxes.</param>
public sealed record PathfindingBoxesAnswer(int Changes, Task<PathfindingPreview?> Unchanged, Task<PathfindingPreview> Boxes);
