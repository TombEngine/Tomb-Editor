using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TestSupport;
using TombIDE.Hosting;
using TombLib.Theming.Wpf;

namespace TombIDE.Tests.Infrastructure;

/// <summary>
/// One long-lived STA thread with a WPF <see cref="Application"/> that has the DarkUI templates, the templates of the shell and the theme of the Toolkit controls, shared by every test of the
/// process. WPF allows one application per process, so a thread per test cannot work once a test needs the application resources.
/// </summary>
internal static class WpfTestHost
{
	private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

	private static int s_startupThemeApplies;

	private static AppThemeService? s_themes;

	private static ServiceCollection? s_services;

	/// <summary>Gets the folder that the renders of a run are written to, for a person to look at.</summary>
	public static string RenderFolder { get; } = Path.Combine(Path.GetTempPath(), "tombide-renders");

	/// <summary>Gets the number of times a theme was applied from the start of the host to the moment it is ready, which is the startup of the shell before its first window: one swap of the palette.</summary>
	public static int StartupThemeApplies
	{
		get
		{
			_ = s_dispatcher.Value;

			return s_startupThemeApplies;
		}
	}

	/// <summary>Gets the theme service of the host, as the shell has it.</summary>
	public static AppThemeService Themes
	{
		get
		{
			_ = s_dispatcher.Value;

			return s_themes!;
		}
	}

	/// <summary>Gets a copy of what the start of the application registered, for a test that adds the services of the program to it.</summary>
	public static IServiceCollection CreateApplicationServices()
	{
		_ = s_dispatcher.Value;

		IServiceCollection copy = new ServiceCollection();

		foreach (ServiceDescriptor descriptor in s_services!)
			copy.Add(descriptor);

		return copy;
	}

	public static Dispatcher Dispatcher => s_dispatcher.Value;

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

	public static void Run(Action action)
		=> Run(() =>
		{
			action();

			return 0;
		});

	/// <summary>Runs the queued dispatcher work, such as the loaded events and the bindings that update at a lower priority.</summary>
	public static void Flush()
	{
		var frame = new DispatcherFrame();

		_ = Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
		Dispatcher.PushFrame(frame);
	}

	/// <summary>Renders an element in the current theme to a bitmap and to a PNG for a person to look at.</summary>
	public static BitmapSource Render(FrameworkElement element, double width, double height, string name)
	{
		element.Measure(new Size(width, height));
		element.Arrange(new Rect(0, 0, width, height));
		element.UpdateLayout();

		// A control that sizes its parts in later passes (the star columns of a data grid) finishes on the dispatcher: the frame is pumped and the layout done again before the picture.
		Flush();
		element.Measure(new Size(width, height));
		element.Arrange(new Rect(0, 0, width, height));
		element.UpdateLayout();

		var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);

		// The window behind the view is the Background of DarkUI, so that the pale ink of the view can be seen in the picture.
		var backdrop = new DrawingVisual();

		using (DrawingContext context = backdrop.RenderOpen())
			context.DrawRectangle((Brush)Application.Current.FindResource("Brush_Background"), null, new Rect(0, 0, width, height));

		bitmap.Render(backdrop);
		bitmap.Render(element);

		_ = Directory.CreateDirectory(RenderFolder);

		var encoder = new PngBitmapEncoder();

		encoder.Frames.Add(BitmapFrame.Create(bitmap));

		using FileStream stream = File.Create(Path.Combine(RenderFolder, name + ".png"));

		encoder.Save(stream);

		return bitmap;
	}

	/// <summary>Waits for a condition from a test body, running the dispatcher meanwhile, because the continuations of the shell and of the studio need it.</summary>
	/// <param name="condition">The condition.</param>
	/// <param name="because">What the test waited for, for the failure message.</param>
	/// <param name="timeoutMilliseconds">How long to wait before the test fails.</param>
	public static void WaitUntil(Func<bool> condition, string because, int timeoutMilliseconds = 20000)
	{
		var watch = System.Diagnostics.Stopwatch.StartNew();

		while (!condition())
		{
			if (watch.ElapsedMilliseconds > timeoutMilliseconds)
				Assert.Fail("Timed out waiting for: " + because);

			var frame = new DispatcherFrame();

			_ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
			Dispatcher.PushFrame(frame);

			Thread.Sleep(5);
		}
	}

	/// <summary>Waits for a task without a result from a test body, running the dispatcher meanwhile.</summary>
	/// <param name="task">The task.</param>
	public static void Await(Task task)
	{
		if (!task.IsCompleted)
		{
			var frame = new DispatcherFrame();

			_ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
			Dispatcher.PushFrame(frame);
		}

		task.GetAwaiter().GetResult();
	}

	/// <summary>Waits for a task from a test body without blocking the dispatcher, because a continuation of the shell needs it.</summary>
	public static T Await<T>(Task<T> task)
	{
		if (!task.IsCompleted)
		{
			var frame = new DispatcherFrame();

			_ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
			Dispatcher.PushFrame(frame);
		}

		return task.GetAwaiter().GetResult();
	}

	private static Dispatcher Start()
	{
		Dispatcher? dispatcher = null;
		using var ready = new ManualResetEventSlim();

		var thread = new Thread(() =>
		{
			void CountApply(ThemeDefinition definition)
				=> s_startupThemeApplies++;

			ThemeManager.ThemeDefinitionChanged += CountApply;

			ServiceCollection services = ShellApplication.Initialize(ThemingTestHost.CreateOptions(), ShellDialogs.Register);

			s_services = services;
			s_themes = (AppThemeService)services.Single(static descriptor => descriptor.ServiceType == typeof(AppThemeService)).ImplementationInstance!;

			// The views read their texts through the Localize extension of the Toolkit, which reads this localizer.
			ShellLocalization.Install(ShellLocalization.Create());

			Application.Current.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/TombIDE;component/Views/ShellTemplates.xaml") });
			// The shell adds its resources and its first window after this point; the count ends here.
			ThemeManager.ThemeDefinitionChanged -= CountApply;

			dispatcher = Dispatcher.CurrentDispatcher;
			ready.Set();
			Dispatcher.Run();
		})
		{
			IsBackground = true,
			Name = "TombIDE tests"
		};

		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		ready.Wait();

		return dispatcher!;
	}
}
