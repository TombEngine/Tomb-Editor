using DarkUI.WPF;
using System.Runtime.ExceptionServices;
using System.Windows.Threading;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// One long-lived STA thread with a WPF <see cref="System.Windows.Application"/> and the DarkUI templates, shared by every test that needs
/// application resources (views, themes, docking).
/// </summary>
/// <remarks>
/// WPF allows one <see cref="System.Windows.Application"/> per process, so a thread per test cannot work once a test needs the application
/// resources. The host starts the application once the way the editors do (<see cref="WPFInitializer"/>) and runs each test body on its
/// dispatcher. Tests that need no application resources keep using <see cref="StaTest"/>.
/// </remarks>
internal static class WpfTestHost
{
	private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

	public static Dispatcher Dispatcher => s_dispatcher.Value;

	/// <summary>Runs a synchronous test body on the dispatcher thread.</summary>
	/// <param name="action">The body.</param>
	public static void Run(Action action)
	{
		Run(() =>
		{
			action();

			return 0;
		});
	}

	/// <summary>Runs a synchronous test body on the dispatcher thread and returns what it returns.</summary>
	/// <typeparam name="T">The result type.</typeparam>
	/// <param name="function">The body.</param>
	/// <returns>The result of the body.</returns>
	public static T Run<T>(Func<T> function)
	{
		ExceptionDispatchInfo? failure = null;
		T result = default!;

		Dispatcher.Invoke(() =>
		{
			try
			{
				result = function();
			}
			catch (Exception exception)
			{
				failure = ExceptionDispatchInfo.Capture(exception);
			}
		});

		failure?.Throw();

		return result;
	}

	/// <summary>Runs an asynchronous test body on the dispatcher thread; its awaits resume there, and the dispatcher keeps running while it waits.</summary>
	/// <param name="body">The body.</param>
	/// <param name="timeout">How long the body may run, 60 seconds by default.</param>
	public static void RunAsync(Func<Task> body, TimeSpan? timeout = null)
	{
		Task task = Dispatcher.InvokeAsync(body).Task.Unwrap();

		Assert.IsTrue(task.Wait(timeout ?? TimeSpan.FromSeconds(60)), "The WPF test did not complete.");

		task.GetAwaiter().GetResult();
	}

	/// <summary>Runs the queued dispatcher work, such as posted notices and background-priority refreshes.</summary>
	/// <remarks>Call it from a test body, which runs on the dispatcher thread.</remarks>
	public static void Flush()
	{
		var frame = new DispatcherFrame();

		Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
		Dispatcher.PushFrame(frame);
	}

	/// <summary>Lets the dispatcher run until a condition holds.</summary>
	/// <param name="condition">The condition.</param>
	/// <param name="because">What the test waited for, for the failure message.</param>
	/// <param name="timeoutMilliseconds">How long to wait before the test fails.</param>
	public static async Task WaitUntilAsync(Func<bool> condition, string because, int timeoutMilliseconds = 10000)
	{
		var watch = System.Diagnostics.Stopwatch.StartNew();

		while (!condition())
		{
			if (watch.ElapsedMilliseconds > timeoutMilliseconds)
				Assert.Fail("Timed out waiting for: " + because);

			await Task.Delay(10);
		}
	}

	private static Dispatcher Start()
	{
		Dispatcher? dispatcher = null;
		using var ready = new ManualResetEventSlim();

		var thread = new Thread(() =>
		{
			WPFInitializer.InitializeWPF(Theme.Dark);

			// An exception that reaches the dispatcher ends the whole test run, and one does in a full run: while a studio stops with its window still shown (the tests that run two studios in one window),
			// WPF raises "Width and Height must be non-negative" from HwndSource.Process_WM_SIZE, for a window that the tests keep at -10000 or for the overlay window of a dock. Closing the project in
			// front of the real executable raises nothing (checked with two open projects), so only that one exception is let through here; any other still ends the run.
			System.Windows.Application.Current.DispatcherUnhandledException += (_, e) =>
			{
				if (e.Exception is ArgumentException && e.Exception.StackTrace?.Contains("HwndSource.Process_WM_SIZE", StringComparison.Ordinal) == true)
					e.Handled = true;
			};

			dispatcher = Dispatcher.CurrentDispatcher;
			ready.Set();
			Dispatcher.Run();
		})
		{
			IsBackground = true,
			Name = "Studio WPF tests"
		};

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();

		if (!ready.Wait(TimeSpan.FromSeconds(30)))
			throw new TimeoutException("The WPF test host did not start.");

		return dispatcher!;
	}
}
