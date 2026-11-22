#nullable enable

using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Helpers;

/// <summary>
/// Waits for a task from synchronous code without deadlocking the UI thread.
/// </summary>
/// <remarks>
/// The CodeKit document coordinator finishes its file work on the thread pool and then marshals view access back
/// to the UI dispatcher. Blocking the UI thread with <c>GetAwaiter().GetResult()</c> therefore deadlocks. On a
/// thread that owns a WPF dispatcher this helper runs a nested dispatcher frame until the task completes, so the
/// marshalled callbacks still execute. On any other thread it blocks normally.
/// This is a stopgap for the synchronous call chains of the current studio; new code must await instead.
/// </remarks>
internal static class DispatcherTaskWaiter
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Waits for <paramref name="task"/> and returns its result, pumping the current dispatcher while waiting.
	/// </summary>
	public static T Wait<T>(Task<T> task)
	{
		PumpUntilCompleted(task);
		return task.GetAwaiter().GetResult();
	}

	/// <summary>
	/// Waits for <paramref name="task"/>, pumping the current dispatcher while waiting, and rethrows its exception.
	/// </summary>
	public static void Wait(Task task)
	{
		PumpUntilCompleted(task);
		task.GetAwaiter().GetResult();
	}

	/// <summary>
	/// Waits for <paramref name="task"/>, pumping the current dispatcher while waiting, and rethrows its exception.
	/// </summary>
	public static void Wait(ValueTask task)
	{
		if (task.IsCompleted)
		{
			task.GetAwaiter().GetResult();
			return;
		}

		Wait(task.AsTask());
	}

	private static void PumpUntilCompleted(Task task)
	{
		if (task.IsCompleted)
			return;

		Dispatcher? dispatcher = Dispatcher.FromThread(Thread.CurrentThread);

		if (dispatcher is null || dispatcher.HasShutdownStarted)
			return;

		var frame = new DispatcherFrame();

		task.ContinueWith(
			_ => frame.Continue = false,
			CancellationToken.None,
			TaskContinuationOptions.ExecuteSynchronously,
			TaskScheduler.Default);

		try
		{
			Dispatcher.PushFrame(frame);
		}
		catch (InvalidOperationException ex)
		{
			// Dispatcher processing is suspended (for example during a layout pass); fall back to blocking.
			s_logger.Warn(ex, "Could not pump the dispatcher while waiting for a document operation; blocking instead.");
		}
	}
}
