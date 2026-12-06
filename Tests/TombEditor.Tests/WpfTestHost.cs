using System.Collections.Concurrent;
using System.Windows;

namespace TombEditor.Tests;

/// <summary>
/// Runs test code on one long-lived STA thread that owns the only <see cref="Application"/> of the test process, which a process can have once.
/// </summary>
internal static class WpfTestHost
{
    private static readonly BlockingCollection<Action> s_queue = [];

    private static readonly ManualResetEventSlim s_started = new();

    private static Application? s_application;

    private static readonly object s_gate = new();

    private static Thread? s_thread;

    /// <summary>Gets the application of the test process. Use it only inside <see cref="Run"/>.</summary>
    public static Application Application
        => s_application ?? throw new InvalidOperationException("The WPF test host has not started: use WpfTestHost.Run.");

    /// <summary>Runs an action on the host thread and rethrows what it throws.</summary>
    public static void Run(Action action)
    {
        EnsureStarted();

        Exception? failure = null;
        using var done = new ManualResetEventSlim();

        s_queue.Add(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                done.Set();
            }
        });

        done.Wait();

        if (failure is not null)
            throw new AssertFailedException(failure.ToString(), failure);
    }

    private static void EnsureStarted()
    {
        lock (s_gate)
        {
            if (s_thread is not null)
                return;

            s_thread = new Thread(Pump) { IsBackground = true, Name = "WPF test host" };
            s_thread.SetApartmentState(ApartmentState.STA);
            s_thread.Start();
        }

        s_started.Wait();
    }

    private static void Pump()
    {
        s_application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        s_started.Set();

        foreach (var action in s_queue.GetConsumingEnumerable())
            action();
    }
}
