using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Runs a test body on a dedicated STA thread that owns a WPF dispatcher, so editors, controllers and their debounce timers
/// work as in the application. The body is asynchronous: an <c>await</c> resumes on the dispatcher thread, and
/// <see cref="WaitUntilAsync"/> lets the dispatcher run (timers, posted work) while the test waits.
/// </summary>
internal static class WpfTest
{
	private static readonly TimeSpan s_defaultTimeout = TimeSpan.FromSeconds(30);

	/// <summary>
	/// Runs <paramref name="body"/> on an STA thread with a dispatcher and rethrows what it throws.
	/// </summary>
	/// <param name="body">The test body.</param>
	/// <param name="timeout">How long the body may run, 30 seconds by default.</param>
	public static void Run(Func<Task> body, TimeSpan? timeout = null)
	{
		ExceptionDispatchInfo? failure = null;

		Thread thread = new(() =>
		{
			Dispatcher dispatcher = Dispatcher.CurrentDispatcher;

			_ = dispatcher.BeginInvoke(async () =>
			{
				try
				{
					await body();
				}
				catch (Exception exception)
				{
					failure = ExceptionDispatchInfo.Capture(exception);
				}
				finally
				{
					dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
				}
			});

			Dispatcher.Run();
		})
		{
			IsBackground = true
		};

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();

		Assert.IsTrue(thread.Join(timeout ?? s_defaultTimeout), "The WPF test did not complete.");

		failure?.Throw();
	}

	/// <summary>
	/// Runs a synchronous <paramref name="body"/> on an STA thread with a dispatcher.
	/// </summary>
	/// <param name="body">The test body.</param>
	public static void Run(Action body)
		=> Run(() =>
		{
			body();

			return Task.CompletedTask;
		});

	/// <summary>
	/// Lets the dispatcher run until a condition holds.
	/// </summary>
	/// <param name="condition">The condition to wait for.</param>
	/// <param name="timeout">How long to wait, 5 seconds by default.</param>
	/// <param name="because">What the test waited for, named in the failure.</param>
	public static async Task WaitUntilAsync(Func<bool> condition, TimeSpan? timeout = null, string because = "the condition")
	{
		DateTime end = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));

		while (!condition())
		{
			if (DateTime.UtcNow > end)
				Assert.Fail($"Timed out waiting for {because}.");

			await Task.Delay(10);
		}
	}

	/// <summary>
	/// Lets the dispatcher run for a while, so debounce timers fire and posted work runs, for a test that asserts that
	/// something did not happen.
	/// </summary>
	/// <param name="duration">How long to let it run.</param>
	public static Task SettleAsync(TimeSpan? duration = null)
		=> Task.Delay(duration ?? TimeSpan.FromMilliseconds(600));
}
