using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using TestSupport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The end of the thread that the view tests share: WPF is torn down on that thread, between two pieces of its work, and the thread that exits the process waits for it.
/// </summary>
[TestClass]
public class StaUiThreadTests
{
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void TheEnd_WaitsForTheWorkThatRuns_AndLeavesTheWorkThatWaits()
    {
        using var working = new ManualResetEventSlim();
        var steps = new List<string>();
        int shutdownThread = 0;

        (Thread thread, Dispatcher dispatcher) = StartThread();

        dispatcher.ShutdownFinished += (_, _) => shutdownThread = Environment.CurrentManagedThreadId;

        _ = dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () =>
        {
            steps.Add("started");
            working.Set();
            Thread.Sleep(200);
            steps.Add("done");
        });

        _ = dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => steps.Add("the next one"));

        Assert.IsTrue(working.Wait(s_patience));
        Assert.IsTrue(StaUiThread.End(thread, dispatcher, s_patience), "The thread still runs");
        Assert.IsFalse(thread.IsAlive);
        Assert.AreEqual(thread.ManagedThreadId, shutdownThread);
        CollectionAssert.AreEqual(new[] { "started", "done" }, steps);
    }

    [TestMethod]
    public void TheEnd_DoesNotWaitForeverForAThreadThatIsStuck()
    {
        using var working = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();

        (Thread thread, Dispatcher dispatcher) = StartThread();

        _ = dispatcher.BeginInvoke(() =>
        {
            working.Set();
            release.Wait(s_patience);
        });

        Assert.IsTrue(working.Wait(s_patience));

        try
        {
            Assert.IsFalse(StaUiThread.End(thread, dispatcher, TimeSpan.FromMilliseconds(100)));
        }
        finally
        {
            release.Set();
        }

        Assert.IsTrue(thread.Join(s_patience));
    }

    // Starts a thread with a data binding, whose engine WPF tears down with the dispatcher.
    private static (Thread Thread, Dispatcher Dispatcher) StartThread()
    {
        var started = new TaskCompletionSource<Dispatcher>();

        var thread = new Thread(() =>
        {
            _ = new TextBlock { DataContext = "text" }.SetBinding(TextBlock.TextProperty, new Binding());
            started.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return (thread, started.Task.GetAwaiter().GetResult());
    }
}
