using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>A dispatcher that keeps what is scheduled until a test runs it, with the latest write of a series being the only one that is waiting.</summary>
internal sealed class ManualDispatcher : IUiDispatcher
{
	private readonly List<Action> _scheduled = [];

	public int Pending => _scheduled.Count;

	public void RunPending()
	{
		Action[] due = [.. _scheduled];

		_scheduled.Clear();

		foreach (Action action in due)
			action();
	}

	public bool CheckAccess()
		=> true;

	public void VerifyAccess()
	{ }

	public void Invoke(Action callback)
		=> callback();

	public T Invoke<T>(Func<T> callback)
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
		_scheduled.Add(callback);

		return new Cancel(this, callback);
	}

	private sealed class Cancel(ManualDispatcher owner, Action callback) : IDisposable
	{
		public void Dispose()
			=> owner._scheduled.Remove(callback);
	}
}
