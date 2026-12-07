using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>
/// A dispatcher that runs every callback at once on the calling thread, for a command host whose test needs the host to have a
/// dispatcher (the agent bridge refuses without one) but no message loop.
/// </summary>
internal sealed class InlineUiDispatcher : IUiDispatcher
{
    public static InlineUiDispatcher Instance { get; } = new();

    public bool CheckAccess()
        => true;

    public void VerifyAccess()
    {
    }

    public void Invoke(Action callback)
        => callback();

    public TResult Invoke<TResult>(Func<TResult> callback)
        => callback();

    public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        callback();

        return Task.CompletedTask;
    }

    public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
        => callback();

    public IDisposable Schedule(TimeSpan delay, Action callback)
    {
        callback();

        return new Scheduled();
    }

    private sealed class Scheduled : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
