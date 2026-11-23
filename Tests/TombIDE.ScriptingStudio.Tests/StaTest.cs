using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace TombIDE.ScriptingStudio.Tests;

/// <summary>
/// Runs a test body on a fresh STA thread with a WPF dispatcher, which views and the host boundary need.
/// </summary>
internal static class StaTest
{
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
