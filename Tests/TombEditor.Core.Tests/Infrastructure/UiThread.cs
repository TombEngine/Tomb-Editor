using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Concurrent;

namespace TombEditor.Tests.Infrastructure;

// A thread that runs what it is given, one after the other, as the thread of a window does.
internal sealed class UiThread : IUiDispatcher, IDisposable
{
    private readonly BlockingCollection<Task> _work = [];
    private readonly Thread _thread;

    public UiThread()
    {
        _thread = new Thread(() =>
        {
            foreach (Task task in _work.GetConsumingEnumerable())
                task.RunSynchronously();
        })
        { IsBackground = true };

        _thread.Start();
    }

    public int Id => _thread.ManagedThreadId;

    public bool CheckAccess()
        => Environment.CurrentManagedThreadId == Id;

    public void VerifyAccess()
        => throw new NotSupportedException();

    public void Invoke(Action callback)
    {
        if (_work.IsAddingCompleted)
            throw new OperationCanceledException();

        var task = new Task(callback);

        _work.Add(task);
        task.GetAwaiter().GetResult();
    }

    public T Invoke<T>(Func<T> callback)
        => throw new NotSupportedException();

    public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
        => throw new NotSupportedException();

    public IDisposable Schedule(TimeSpan delay, Action callback)
        => throw new NotSupportedException();

    public void Dispose()
    {
        if (_work.IsAddingCompleted)
            return;

        _work.CompleteAdding();
        _thread.Join();
    }
}
