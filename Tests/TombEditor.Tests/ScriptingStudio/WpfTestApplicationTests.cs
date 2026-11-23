using System.Windows;
using System.Windows.Threading;

namespace TombEditor.Tests.ScriptingStudio;

[TestClass]
public sealed class WpfTestApplicationTests
{
    [TestMethod]
    public void Ensure_ReturnsOneApplicationThatOutlivesTheThreadThatAskedForIt()
    {
        Application? first = null;
        Application? second = null;

        StaTestHelper.RunInSta(() => first = WpfTestApplication.Ensure());
        StaTestHelper.RunInSta(() => second = WpfTestApplication.Ensure());

        Assert.IsNotNull(first);
        Assert.AreSame(first, second, "every test gets the same application");
        Assert.AreSame(first, Application.Current);
        Assert.IsTrue(first.Dispatcher.Thread.IsAlive, "the thread of the first test is gone, the thread of the application is not");
        Assert.IsFalse(first.Dispatcher.HasShutdownStarted);
    }

    [TestMethod]
    public void Ensure_LeavesTheProcessAbleToRunDispatcherFramesOnLaterThreads()
    {
        StaTestHelper.RunInSta(() => _ = WpfTestApplication.Ensure());

        // The tests of a dock host pump a frame like this one, and skip when the application of an earlier test has no thread any more.
        StaTestHelper.RunInSta(() =>
        {
            var frame = new DispatcherFrame();

            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        });
    }
}
