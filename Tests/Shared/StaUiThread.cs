using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.WPF;

namespace TestSupport;

/// <summary>
/// One STA thread with one WPF <see cref="Application"/> for every view test of a test project. A process can hold a single application, and the
/// application belongs to the thread that created it, so the tests that build a view run their code on this thread. The application has the
/// DarkUI.WPF resources and the Dark theme through <see cref="DarkUiTestApplication"/>.
/// </summary>
/// <remarks>
/// This file is linked into every test project that builds a view on an application of its own (R8 plan, section 2.2). The projects that start their
/// application through <c>WPFInitializer.InitializeWPF</c> have a host of their own.
/// </remarks>
internal static class StaUiThread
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
        var started = new TaskCompletionSource<Dispatcher>();

        var thread = new Thread(() =>
        {
            try
            {
                AppLocalization.Instance.LoadLanguage("en");

                var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

                DarkUiTestApplication.Install(application);
                started.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception exception)
            {
                started.SetException(exception);

                return;
            }

            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "Test UI thread"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return started.Task.GetAwaiter().GetResult();
    }
}
