using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace WadTool.Tests.Infrastructure;

/// <summary>A dispatcher over the thread of the test, which keeps what is posted until the test runs it, with the async flow of the caller as the one of WPF does.</summary>
internal sealed class QueueingDispatcher : IUiDispatcher
{
    private readonly List<Action> _posted = [];

    public bool CheckAccess()
        => true;

    public void VerifyAccess()
    { }

    public void Invoke(Action callback)
        => callback();

    public TResult Invoke<TResult>(Func<TResult> callback)
        => callback();

    public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
    {
        callback();

        return Task.CompletedTask;
    }

    public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
    {
        ExecutionContext? flow = ExecutionContext.Capture();

        _posted.Add(flow is null ? callback : () => ExecutionContext.Run(flow, _ => callback(), null));
    }

    public IDisposable Schedule(TimeSpan delay, Action callback)
        => throw new NotSupportedException();

    /// <summary>Runs what was posted until now; what that posts waits for the next call.</summary>
    public void RunPosted()
    {
        Action[] posted = [.. _posted];

        _posted.Clear();

        foreach (Action callback in posted)
            callback();
    }
}
