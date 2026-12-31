using System;
using System.Collections.Concurrent;
using System.Threading;

namespace TestSupport;

/// <summary>
/// Runs sent callbacks at once and keeps posted callbacks until <see cref="RunPending"/> runs them on the calling thread, like the
/// UI thread of an application does, so that the state under test is only touched by the test thread.
/// </summary>
internal sealed class QueuedSynchronizationContext : SynchronizationContext
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _posted = [];

    public override void Send(SendOrPostCallback callback, object? state)
        => callback(state);

    public override void Post(SendOrPostCallback callback, object? state)
        => _posted.Add((callback, state));

    /// <summary>
    /// Runs the posted callbacks, waiting up to the timeout for the first one. Returns whether any ran.
    /// </summary>
    public bool RunPending(TimeSpan timeout)
    {
        bool ran = false;

        while (_posted.TryTake(out var item, ran ? TimeSpan.Zero : timeout))
        {
            item.Callback(item.State);
            ran = true;
        }

        return ran;
    }

    /// <summary>
    /// Runs the next posted callback only, waiting up to the timeout for it. Returns whether there was one.
    /// </summary>
    public bool RunNext(TimeSpan timeout)
    {
        if (!_posted.TryTake(out var item, timeout))
            return false;

        item.Callback(item.State);

        return true;
    }
}
