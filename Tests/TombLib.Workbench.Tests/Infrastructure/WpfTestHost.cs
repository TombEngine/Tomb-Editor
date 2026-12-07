using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Threading;
using TestSupport;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Wpf.Theming;
using TombLib.WPF;

namespace TombLib.Workbench.Tests.Infrastructure;

/// <summary>
/// One long-lived STA thread with a WPF <see cref="System.Windows.Application"/> and the DarkUI templates, shared by every test of the process.
/// </summary>
/// <remarks>
/// WPF allows one <see cref="System.Windows.Application"/> per process, so a thread per test cannot work once a test needs the application
/// resources. The host starts the application once the way the editors do (<see cref="WPFInitializer"/>) and runs each test body on its
/// dispatcher.
/// </remarks>
internal static class WpfTestHost
{
    private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

    private static AppThemeService? s_themes;
    private static string? s_themesFolder;

    public static Dispatcher Dispatcher => s_dispatcher.Value;

    /// <summary>Gets the theme service that <see cref="WPFInitializer"/> made, with the bridge of the Workbench registered as the products do. Use it on the dispatcher thread.</summary>
    public static AppThemeService Themes
    {
        get
        {
            _ = Dispatcher;

            return s_themes!;
        }
    }

    /// <summary>Writes a theme file into the folder of the user themes of the host and reads the catalog again, so the theme can be picked by its id (<c>user.</c> and the file name).</summary>
    /// <param name="fileName">The name of the file, with its extension.</param>
    /// <param name="content">The text of the file.</param>
    public static void WriteUserTheme(string fileName, string content)
    {
        _ = Dispatcher;

        Directory.CreateDirectory(s_themesFolder!);
        File.WriteAllText(Path.Combine(s_themesFolder!, fileName), content);
        Themes.Reload();
    }

    /// <summary>Deletes a theme file that <see cref="WriteUserTheme"/> wrote and reads the catalog again.</summary>
    /// <param name="fileName">The name of the file.</param>
    public static void DeleteUserTheme(string fileName)
    {
        File.Delete(Path.Combine(s_themesFolder!, fileName));
        Themes.Reload();
    }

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

    /// <summary>Runs the queued dispatcher work, such as posted notices and the background-priority refreshes of the emitted controls.</summary>
    /// <remarks>Call it from a test body, which runs on the dispatcher thread, so the nested frame is the only way work queued there runs.</remarks>
    public static void Flush()
    {
        var frame = new DispatcherFrame();

        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    /// <summary>Pumps the dispatcher until a condition holds, for state that arrives after an asynchronous step such as a palette query.</summary>
    /// <param name="condition">The condition to wait for.</param>
    /// <param name="because">What the test waited for, for the failure message.</param>
    /// <param name="timeoutMilliseconds">How long to wait before the test fails.</param>
    public static void WaitUntil(Func<bool> condition, string because, int timeoutMilliseconds = 10000)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.ElapsedMilliseconds > timeoutMilliseconds)
                Assert.Fail("Timed out waiting for: " + because);

            var frame = new DispatcherFrame();

            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(5);
        }
    }

    /// <summary>Waits for a task from a test body without blocking the dispatcher, because a continuation may need it.</summary>
    public static T Await<T>(Task<T> task)
    {
        if (!task.IsCompleted)
        {
            var frame = new DispatcherFrame();

            task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
        }

        return task.GetAwaiter().GetResult();
    }

    /// <summary>Waits for a task without a result from a test body, without blocking the dispatcher.</summary>
    public static void Await(Task task)
    {
        if (!task.IsCompleted)
        {
            var frame = new DispatcherFrame();

            task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
        }

        task.GetAwaiter().GetResult();
    }

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            s_themesFolder = Path.Combine(Path.GetTempPath(), "tomb-workbench-tests-themes-" + Guid.NewGuid().ToString("N"));

            ServiceCollection services = WPFInitializer.InitializeWPF(ThemingTestHost.CreateOptions(userFolder: s_themesFolder), registerThemeContributors: NickelonyThemeBridge.EnsureRegistered);

            s_themes = (AppThemeService)services.Single(static descriptor => descriptor.ServiceType == typeof(AppThemeService)).ImplementationInstance!;
            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "Workbench WPF tests"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        if (!ready.Wait(TimeSpan.FromSeconds(30)))
            throw new TimeoutException("The WPF test host did not start.");

        return dispatcher!;
    }
}
