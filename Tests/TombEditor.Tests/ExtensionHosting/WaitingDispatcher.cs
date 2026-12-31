using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// A UI thread that is busy until the test lets it go on.
/// </summary>
internal sealed class WaitingDispatcher : IUiDispatcher
{
    private readonly object _lock = new();

    // Background work adds to it.
    private List<Action> _waiting = [];

    public void Run()
    {
        List<Action> actions;

        lock (_lock)
            (actions, _waiting) = (_waiting, []);

        actions.ForEach(static action => action());
    }

    /// <summary>Waits until something is there to run, and runs it.</summary>
    /// <returns>A task that ends then.</returns>
    public async Task RunNextAsync()
    {
        await WaitForWorkAsync();
        Run();
    }

    /// <summary>Waits until something is there to run.</summary>
    /// <returns>A task that ends then.</returns>
    public async Task WaitForWorkAsync()
    {
        while (!HasWork())
            await Task.Delay(5);
    }

    /// <summary>Runs what comes until a task has ended.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="task">The task.</param>
    /// <returns>Its result.</returns>
    public async Task<T> RunUntilDoneAsync<T>(Task<T> task)
    {
        while (!task.IsCompleted)
        {
            Run();
            await Task.Delay(5);
        }

        return await task;
    }

    private bool HasWork()
    {
        lock (_lock)
            return _waiting.Count > 0;
    }

    public bool CheckAccess()
        => false;

    public Task<T> InvokeAsync<T>(Func<T> callback, CancellationToken cancellationToken = default)
    {
        var result = new TaskCompletionSource<T>();

        lock (_lock)
        {
            _waiting.Add(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    result.SetCanceled(cancellationToken);
                else
                    result.SetResult(callback());
            });
        }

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
