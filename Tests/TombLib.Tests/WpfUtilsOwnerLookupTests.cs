using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TombLib.WPF;

namespace TombLib.Tests;

/// <summary>
/// The owner lookup of <see cref="WPFUtils"/> without a WPF application. It finds the windows through the presentation sources of every thread, and must
/// skip the windows that belong to another thread.
/// </summary>
/// <remarks>
/// No test of this project creates an <see cref="Application"/>, which the first assertion checks, so the lookup takes the branch without an application.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class WpfUtilsOwnerLookupTests
{
    [TestMethod]
    public void WindowOfAnotherThreadIsNotAnOwnerWithoutAnApplication()
    {
        Assert.IsNull(Application.Current, "A test created an Application, so the lookup would not take the branch that this test is for.");

        using var host = new InvisibleWindowHost();

        // The test thread does not own the window; reading it from here must neither throw nor wait for the thread of the window.
        Assert.IsNull(WPFUtils.GetOwnerWindow(IntPtr.Zero));
        Assert.IsNull(WPFUtils.GetOwnerWindow(host.Handle));
        Assert.AreEqual(IntPtr.Zero, WPFUtils.GetWindowOwner().Handle);
    }

    [TestMethod]
    public void WindowOfTheCallingThreadIsFoundWithoutAnApplication()
    {
        Assert.IsNull(Application.Current, "A test created an Application, so the lookup would not take the branch that this test is for.");

        using var host = new InvisibleWindowHost();

        Assert.AreSame(host.Window, host.Run(() => WPFUtils.GetOwnerWindow(host.Handle)));
    }

    /// <summary>
    /// A shown window on a thread of its own that the user does not see: it is far outside every screen, 1 by 1 pixels, without a border, a taskbar button or
    /// activation, and fully transparent. The thread runs a dispatcher until the host is disposed.
    /// </summary>
    private sealed class InvisibleWindowHost : IDisposable
    {
        private readonly Thread _thread;
        private Dispatcher? _dispatcher;
        private Window? _window;
        private IntPtr _handle;

        public InvisibleWindowHost()
        {
            using var created = new ManualResetEventSlim();

            _thread = new Thread(() =>
            {
                _dispatcher = Dispatcher.CurrentDispatcher;
                _window = new Window
                {
                    Left = -32000.0,
                    Top = -32000.0,
                    Width = 1.0,
                    Height = 1.0,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Opacity = 0.0,
                    ShowInTaskbar = false,
                    ShowActivated = false
                };

                _window.Show();
                _handle = new WindowInteropHelper(_window).Handle;
                created.Set();

                Dispatcher.Run();
            })
            {
                IsBackground = true
            };

            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();

            Assert.IsTrue(created.Wait(TimeSpan.FromSeconds(30)), "The window of the other thread was not created.");
        }

        public Window Window => _window ?? throw new InvalidOperationException("The window was not created.");

        public IntPtr Handle => _handle;

        /// <summary>Runs a function on the thread of the window.</summary>
        public T Run<T>(Func<T> function)
            => (_dispatcher ?? throw new InvalidOperationException("The thread was not started.")).Invoke(function);

        public void Dispose()
        {
            if (_dispatcher is not { } dispatcher)
                return;

            try
            {
                dispatcher.Invoke(() => _window?.Close());
            }
            finally
            {
                dispatcher.InvokeShutdown();
                _thread.Join(TimeSpan.FromSeconds(30));
            }
        }
    }
}
