using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading.Tasks;

namespace TombEditor.Tests.ScriptingStudio;

/// <summary>
/// A dispatcher that runs every callback at once on the calling thread, so a coordinator test needs no message loop.
/// </summary>
internal sealed class InlineUiDispatcher : IUiDispatcher
{
	public static InlineUiDispatcher Instance { get; } = new();

	public bool CheckAccess() => true;

	public void VerifyAccess() { }

	public void Invoke(Action callback) => callback();

	public TResult Invoke<TResult>(Func<TResult> callback) => callback();

	public Task InvokeAsync(Action callback)
	{
		callback();
		return Task.CompletedTask;
	}

	public void Post(Action callback, UiDispatcherPriority priority = UiDispatcherPriority.Normal) => callback();

	public IDisposable Schedule(TimeSpan delay, Action callback)
	{
		callback();
		return new Scheduled();
	}

	private sealed class Scheduled : IDisposable
	{
		public void Dispose() { }
	}
}
