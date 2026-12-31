using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace TombLib.Test;

internal static class StaTest
{
    // Only ends a test that hangs. The first test of the process also waits until WPF is loaded, which took 14 seconds on a busy build machine.
    private static readonly TimeSpan s_limit = TimeSpan.FromMinutes(1);

    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => {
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
                if (!Dispatcher.CurrentDispatcher.HasShutdownStarted)
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(s_limit), "The WPF test did not complete.");
        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
