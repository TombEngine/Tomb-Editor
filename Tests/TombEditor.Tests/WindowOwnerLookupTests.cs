using System.Windows;
using System.Windows.Interop;
using TestSupport;
using TombLib.WPF;

namespace TombEditor.Tests;

/// <summary>
/// The owner lookup of <see cref="WPFUtils"/> reads windows that belong to the user interface thread. From another thread it returns no owner instead of
/// failing or waiting for the user interface thread.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WindowOwnerLookupTests
{
    [TestMethod]
    public void MainWindowIsTheOwnerOnTheUserInterfaceThread()
    {
        StaUiThread.Run(() =>
        {
            var application = Application.Current;
            var previousMain = application.MainWindow;
            var window = new Window();
            var handle = new WindowInteropHelper(window).EnsureHandle();

            application.MainWindow = window;

            try
            {
                Assert.AreSame(window, WPFUtils.GetOwnerWindow(IntPtr.Zero));
                Assert.AreSame(window, WPFUtils.GetOwnerWindow(handle));
                Assert.AreEqual(handle, WPFUtils.GetWindowOwner().Handle);
            }
            finally
            {
                application.MainWindow = previousMain;
                window.Close();
            }
        });
    }

    [TestMethod]
    public void NoOwnerIsFoundFromAnotherThreadWhileAMainWindowExists()
    {
        Window? window = null;
        Window? previousMain = null;
        IntPtr handle = IntPtr.Zero;

        StaUiThread.Run(() =>
        {
            window = new Window();
            handle = new WindowInteropHelper(window).EnsureHandle();
            previousMain = Application.Current.MainWindow;
            Application.Current.MainWindow = window;
        });

        try
        {
            var (active, byHandle, ownerHandle) = RunOnThreadWithoutDispatcher(
                () => (WPFUtils.GetOwnerWindow(IntPtr.Zero), WPFUtils.GetOwnerWindow(handle), WPFUtils.GetWindowOwner().Handle));

            Assert.IsNull(active);
            Assert.IsNull(byHandle);
            Assert.AreEqual(IntPtr.Zero, ownerHandle);
        }
        finally
        {
            StaUiThread.Run(() =>
            {
                Application.Current.MainWindow = previousMain;
                window!.Close();
            });
        }
    }

    private static T RunOnThreadWithoutDispatcher<T>(Func<T> work)
    {
        T? result = default;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                result = work();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        })
        {
            IsBackground = true
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "The lookup did not finish; it waits for another thread.");

        if (failure is not null)
            throw new AssertFailedException(failure.ToString(), failure);

        return result!;
    }
}
