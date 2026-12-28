using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// A UI thread that is busy until the test lets it go on.
/// </summary>
internal sealed class WaitingDispatcher : IUiDispatcher
{
    private readonly List<Action> _waiting = [];

    public void Run()
    {
        _waiting.ForEach(static action => action());
        _waiting.Clear();
    }

    public bool CheckAccess()
        => false;

    public Task<T> InvokeAsync<T>(Func<T> callback, CancellationToken cancellationToken = default)
    {
        var result = new TaskCompletionSource<T>();

        _waiting.Add(() =>
        {
            if (cancellationToken.IsCancellationRequested)
                result.SetCanceled(cancellationToken);
            else
                result.SetResult(callback());
        });

        return result.Task;
    }

    public void VerifyAccess()
        => throw new NotSupportedException();

    public void Invoke(Action callback)
        => throw new NotSupportedException();

    public T Invoke<T>(Func<T> callback)
        => throw new NotSupportedException();

    public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
        => throw new NotSupportedException();

    public IDisposable Schedule(TimeSpan delay, Action callback)
        => throw new NotSupportedException();
}
