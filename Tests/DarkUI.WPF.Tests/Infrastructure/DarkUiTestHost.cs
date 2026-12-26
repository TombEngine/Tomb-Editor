using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF;

namespace DarkUI.WPF.Tests.Infrastructure;

/// <summary>
/// One long-lived STA thread with a WPF <see cref="Application"/> and the DarkUI templates, shared by every test of the process.
/// </summary>
/// <remarks>
/// WPF allows one <see cref="Application"/> per process. The host starts it the way <c>WPFInitializer</c> does for the editors (the
/// DarkUI <c>Generic.xaml</c> merged first, the palette applied by <see cref="ThemeManager"/>), but without the rest of TombLib.WPF, so
/// that the tests of DarkUI.WPF depend on DarkUI.WPF alone. It never shows a window: the tests lay elements out and draw them with
/// <see cref="System.Windows.Media.Imaging.RenderTargetBitmap"/>, which is the software rasterizer, so no GPU is needed.
/// </remarks>
internal static class DarkUiTestHost
{
    /// <summary>The themes of the matrix, in the order of the <see cref="Theme"/> enum.</summary>
    public static readonly Theme[] Themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

    public static Dispatcher Dispatcher => s_dispatcher.Value;

    public static void Run(Action action)
    {
        Run(() =>
        {
            action();

            return 0;
        });
    }

    public static T Run<T>(Func<T> function)
    {
        var completion = new TaskCompletionSource<T>();

        Dispatcher.Invoke(() =>
        {
            try
            {
                completion.SetResult(function());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        return completion.Task.GetAwaiter().GetResult();
    }

    /// <summary>Applies a palette and runs a body on it, then puts Dark back so that the next test starts from the same state.</summary>
    public static void WithTheme(Theme theme, Action action)
    {
        Run(() =>
        {
            try
            {
                ThemeManager.Apply(theme);
                action();
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            // The first DPI that is registered in a process becomes the default of every visual that has none, so a test that renders at
            // another scale (SetRootDpi) would otherwise move all later tests to that scale. Register 96 dpi before anything else can.
            VisualTreeHelper.SetRootDpi(new DrawingVisual(), new DpiScale(1.0, 1.0));

            var application = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };

            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Generic.xaml")
            });

            ThemeManager.Apply(Theme.Dark);

            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "DarkUI WPF tests"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        if (!ready.Wait(TimeSpan.FromSeconds(30)))
            throw new TimeoutException("The WPF test host did not start.");

        return dispatcher ?? throw new InvalidOperationException("The WPF test host did not publish its dispatcher.");
    }
}
