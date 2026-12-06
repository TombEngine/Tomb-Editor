using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombLib.WPF;

namespace TombEditor.Tests;

/// <summary>
/// One STA thread with one WPF <see cref="Application"/> for every view test of the project. A process can hold a single application, and the
/// application belongs to the thread that created it, so the tests that build a view run their code on this thread.
/// </summary>
internal static class UiThread
{
    private static readonly Lazy<Dispatcher> s_dispatcher = new(Start);

    /// <summary>Runs an action on the UI thread and waits for it; the exception of the action is thrown again on the caller.</summary>
    /// <param name="action">The action.</param>
    public static void Run(Action action)
    {
        Exception? failure = null;

        s_dispatcher.Value.Invoke(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        if (failure is not null)
            throw new AssertFailedException(failure.ToString(), failure);
    }

    private static Dispatcher Start()
    {
        Dispatcher? dispatcher = null;
        using var ready = new ManualResetEventSlim();

        var thread = new Thread(() =>
        {
            Localizer.Instance.LoadLanguage("en");

            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

            DarkUiTestApplication.Install(application);

            dispatcher = Dispatcher.CurrentDispatcher;
            ready.Set();

            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "TombEditor.Tests UI thread"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();

        return dispatcher ?? throw new InvalidOperationException("The UI thread of the tests did not start.");
    }
}
