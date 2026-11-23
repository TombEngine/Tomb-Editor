using System.Runtime.ExceptionServices;
using System.Windows.Threading;
using DarkUI.WPF;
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

    /// <summary>Runs queued dispatcher work, such as the background-priority state refreshes of the emitted controls.</summary>
    public static void Flush()
        => Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            WPFInitializer.InitializeWPF(Theme.Dark);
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
