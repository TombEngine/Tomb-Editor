using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Threading;
using TombLib.Theming.Wpf;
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

	private static AppThemeService? s_themes;
	private static readonly FaultableThemeStore s_themeStore = new();

	public static Dispatcher Dispatcher => s_dispatcher.Value;

	/// <summary>Gets the store of the theme of the host, which a test makes refuse to save.</summary>
	public static FaultableThemeStore ThemeStore
	{
		get
		{
			_ = Dispatcher;

			return s_themeStore;
		}
	}

	/// <summary>Gets the theme service that <see cref="WPFInitializer"/> made: the studio takes it from its container, and a test registers the bridge of the Workbench with it.</summary>
	public static AppThemeService Themes
	{
		get
		{
			_ = Dispatcher;

			return s_themes!;
		}
	}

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
			ServiceCollection services = WPFInitializer.InitializeWPF(new AppThemeOptions(s_themeStore, Path.Combine(Path.GetTempPath(), "tomb-theming-test-" + Guid.NewGuid().ToString("N")))
			{
				Debounce = TimeSpan.FromMilliseconds(20),
				TextRendering = TextRenderingStore.InMemory()
			});

			s_themes = (AppThemeService)services.Single(static descriptor => descriptor.ServiceType == typeof(AppThemeService)).ImplementationInstance!;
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
