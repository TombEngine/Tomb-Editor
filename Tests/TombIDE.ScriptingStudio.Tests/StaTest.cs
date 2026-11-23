using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Tests;

/// <summary>
/// Runs a test body on a fresh STA thread with a WPF dispatcher, which views and the host boundary need.
/// </summary>
internal static class StaTest
{
	/// <summary>
	/// Waits for a task while the thread keeps pumping messages, so a continuation that was posted to the WinForms or WPF context can run. Blocking the thread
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

			Application.DoEvents();
			Thread.Sleep(5);
		}

		task.GetAwaiter().GetResult();
	}

	public static void Run(Action action)
	{
		Exception? failure = null;

		var thread = new Thread(() =>
		{
			try
			{
				action();
			}
			catch (Exception exception)
			{
				failure = exception;
			}
			finally
			{
				if (!Dispatcher.CurrentDispatcher.HasShutdownStarted)
					Dispatcher.CurrentDispatcher.InvokeShutdown();
			}
		})
		{ IsBackground = true };

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();

		Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "The STA test did not complete.");

		if (failure is not null)
			ExceptionDispatchInfo.Capture(failure).Throw();
	}
}
