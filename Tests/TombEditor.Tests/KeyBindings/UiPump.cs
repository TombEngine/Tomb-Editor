using System.Diagnostics;
using System.Windows.Threading;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// Runs the queued work of the dispatcher from a test body that is on the dispatcher thread, so a continuation that needs the thread can run.
/// </summary>
internal static class UiPump
{
    /// <summary>Waits for a task without blocking the dispatcher.</summary>
    /// <param name="task">The task.</param>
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

    /// <summary>Runs the work that is queued at the priority of an idle context.</summary>
    public static void Flush()
    {
        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    /// <summary>Runs the dispatcher until a condition holds or a time has passed.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="timeout">How long to wait.</param>
    /// <returns><see langword="true"/> when the condition held.</returns>
    public static bool WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (!condition() && watch.Elapsed < timeout)
        {
            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(5);
        }

        return condition();
    }

    /// <summary>Runs the dispatcher until a condition holds.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="because">What the test waited for, for the failure message.</param>
    public static void WaitUntil(Func<bool> condition, string because)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            if (watch.ElapsedMilliseconds > 10000)
                Assert.Fail("Timed out waiting for: " + because);

            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(5);
        }
    }
}
