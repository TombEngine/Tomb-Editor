using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Collections.Concurrent;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// A thread that runs what is brought to it one after the other, as the UI thread of the program does: what a test awaits on it goes on there, and so does what other threads post to it as the dispatcher of
/// the shell.
/// </summary>
internal sealed class PumpThread : SynchronizationContext, IUiDispatcher
{
	private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = [];
	private readonly int _id = Environment.CurrentManagedThreadId;

	private PumpThread()
	{ }

	/// <summary>Runs a test on a new thread and waits for it. What fails in the test, or in something that was posted while it ran, fails here.</summary>
	/// <param name="body">The test, which gets the dispatcher of the thread.</param>
	public static void Run(Func<PumpThread, Task> body)
	{
		Exception? failure = null;
		var thread = new Thread(() =>
		{
			var pump = new PumpThread();

			SetSynchronizationContext(pump);

			try
			{
				Task task = body(pump);

				pump.RunUntil(task);
				task.GetAwaiter().GetResult();
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		});

		thread.Start();
		thread.Join();

		if (failure is not null)
			throw new AssertFailedException("The body failed: " + failure.Message, failure);
	}

	private void RunUntil(Task task)
	{
		while (!task.IsCompleted)
		{
			if (_queue.TryTake(out (SendOrPostCallback Callback, object? State) item, 20))
				item.Callback(item.State);
		}
	}

	public override void Post(SendOrPostCallback d, object? state)
		=> _queue.Add((d, state));

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
		=> Post(static state => ((Action)state!)(), callback);

	public bool CheckAccess()
		=> Environment.CurrentManagedThreadId == _id;

	public void VerifyAccess()
	{
		if (!CheckAccess())
			throw new InvalidOperationException("This is not the UI thread of the test.");
	}

	public void Invoke(Action callback)
		=> Invoke(() =>
		{
			callback();

			return true;
		});

	public T Invoke<T>(Func<T> callback)
	{
		if (CheckAccess())
			return callback();

		var task = new Task<T>(callback);

		Post(task.RunSynchronously);

		return task.GetAwaiter().GetResult();
	}

	public Task InvokeAsync(Action callback, CancellationToken cancellationToken = default)
	{
		var task = new Task(callback, cancellationToken);

		Post(() =>
		{
			if (!task.IsCompleted)
				task.RunSynchronously();
		});

		return task;
	}

	public IDisposable Schedule(TimeSpan delay, Action callback)
		=> new Timer(_ => Post(callback), null, delay, Timeout.InfiniteTimeSpan);
}
