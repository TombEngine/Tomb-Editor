using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombIDE.ScriptingStudio.Tests;

/// <summary>
/// A dispatcher that runs everything on the calling thread, so tests can compose the studio without a WPF dispatcher.
/// </summary>
internal sealed class UiDispatcherStub : IUiDispatcher
{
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
		if (cancellationToken.IsCancellationRequested)
			return Task.FromCanceled(cancellationToken);

		callback();

		return Task.CompletedTask;
	}

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal)
		=> callback();

	public IDisposable Schedule(TimeSpan delay, Action callback)
		=> new Timer(_ => callback(), null, delay, Timeout.InfiniteTimeSpan);
}
