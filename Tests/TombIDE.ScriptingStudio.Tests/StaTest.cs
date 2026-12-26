using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Tests;

/// <summary>
/// Runs a test body on the STA thread that owns the WPF <see cref="System.Windows.Application"/> of the test process, which views and the
/// host boundary need.
/// </summary>
/// <remarks>
/// WPF allows one <see cref="System.Windows.Application"/> per process, and a view that is created on another thread reaches the application
/// resources of the first one and fails with a cross-thread error. Every test that creates a WPF object therefore runs on the one
/// thread of <see cref="Infrastructure.WpfTestHost"/>.
/// </remarks>
internal static class StaTest
{
	/// <summary>
	/// Waits for a task while the thread keeps pumping messages, so a continuation that was posted to the WPF context can run. Blocking the thread
	/// without pumping would deadlock every such continuation.
	/// </summary>
	/// <param name="task">The task to wait for.</param>
	/// <param name="timeout">How long to wait; the default is 30 seconds.</param>
	public static void Pump(Task task, TimeSpan? timeout = null)
	{
		DateTime deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(30));

		while (!task.IsCompleted)
		{
			Assert.IsTrue(DateTime.UtcNow < deadline, "The task did not complete while the thread pumped messages.");

			DoEvents();
			Thread.Sleep(5);
		}

		task.GetAwaiter().GetResult();
	}

	// Runs the queued work of the dispatcher of this thread once: the work of every priority down to Background.
	private static void DoEvents()
	{
		var frame = new DispatcherFrame();

		_ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
		Dispatcher.PushFrame(frame);
	}

	/// <summary>
	/// Runs a test body on the thread of the WPF application of the process and rethrows what it throws.
	/// </summary>
	/// <param name="action">The body.</param>
	public static void Run(Action action)
		=> Infrastructure.WpfTestHost.Run(action);
}
