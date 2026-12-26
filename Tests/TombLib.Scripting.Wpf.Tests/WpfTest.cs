using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// Runs a test body on a dedicated STA thread that owns a WPF dispatcher, so editors, controllers and their debounce timers
/// work as in the application. The body is asynchronous: an <c>await</c> resumes on the dispatcher thread, and
/// <see cref="WaitUntilAsync"/> lets the dispatcher run (timers, posted work) while the test waits.
/// </summary>
/// <remarks>
/// A test must never create a WPF <see cref="Application"/> on the thread of its body: the application outlives the thread, stays the
/// <see cref="Application.Current"/> of the process with no dispatcher to run, and the later tests that find it cannot use it (the
/// same hazard made two dock tests of <c>TombEditor.Tests</c> skip in a full run). <see cref="Run(Func{Task}, TimeSpan?)"/> fails a
/// body that leaves one behind; a test that needs application resources takes the process-wide application of
/// <c>WpfTestApplication.Ensure()</c>, which a thread of its own owns for the life of the process.
/// </remarks>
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

					if (IsStranded(dispatcher))
						throw new InvalidOperationException("The test created a WPF Application on its own thread, which stays behind when the thread ends and breaks the later tests of the process. Take the application from WpfTestApplication.Ensure().");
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

	// The application of the process belongs to the dispatcher of this thread only when the test created it here.
	private static bool IsStranded(Dispatcher dispatcher)
		=> Application.Current is { } application && application.Dispatcher == dispatcher;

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
	/// <summary>
	/// Lets the dispatcher of the test run until nothing is queued at a priority above idle, several times in a row. What the editor
	/// schedules for later (the render and layout passes, the background and idle operations of the controls) has run when it returns,
	/// so a test that typed or published something calls it instead of waiting a fixed time. A timer that has not elapsed is not an
	/// operation: wait for its effect with <see cref="WaitUntilAsync"/>.
	/// </summary>
	/// <param name="rounds">How many idle turns to wait for.</param>
	/// <returns>A task that completes after the last idle turn.</returns>
	public static async Task IdleAsync(int rounds = 3)
	{
		for (int round = 0; round < rounds; round++)
			await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
	}

	public static Task SettleAsync(TimeSpan? duration = null)
		=> Task.Delay(duration ?? TimeSpan.FromMilliseconds(600));
}
