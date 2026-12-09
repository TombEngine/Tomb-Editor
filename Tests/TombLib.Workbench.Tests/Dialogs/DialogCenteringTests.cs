using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Nickelony.Toolkit.Dialogs.Wpf;
using TestSupport;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Tests.Dialogs;

/// <summary>
/// The message boxes and the dialogs of the services open centered over their owner (round 6, F102), whether the owner is a WPF window, a WPF window that the host registered as the owner of
/// every dialog, or a native window that only a handle names (the WinForms form that hosts TombIDE), and whether it is maximized.
/// </summary>
[TestClass]
public class DialogCenteringTests
{
    private const double Tolerance = 2.0;
    private const int ShowNoActivate = 4;
    private const int Maximize = 3;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageBox_IsCenteredOverItsWpfOwner(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithWpfOwner(isOwnerMaximized, owner =>
        {
            var service = new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwner = () => owner });

            (double x, double y) = ShowBox(service, owner, out Window? boxOwner);

            Assert.AreSame(owner, boxOwner, "The box is owned by the window that the host named.");
            AssertCentered(x, y, "message box over a WPF owner, maximized: " + isOwnerMaximized);
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageBox_OfAHostWithARegisteredWpfWindow_IsOwnedByThatWindowAndCenteredOverIt(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithWpfOwner(isOwnerMaximized, owner =>
        {
            DialogOwner.Register(new WindowInteropHelper(owner).Handle);

            try
            {
                (double x, double y) = ShowBox(new WorkbenchMessageBoxService(), owner, out Window? boxOwner);

                Assert.AreSame(owner, boxOwner, "A box that names no owner is owned by the registered window, not only by its handle.");
                AssertCentered(x, y, "message box over the registered WPF window, maximized: " + isOwnerMaximized);
            }
            finally
            {
                DialogOwner.Register(0);
            }
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageBox_OfAHostWithANativeOwner_IsCenteredOverTheVisibleFrameOfTheOwner(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithNativeOwner(isOwnerMaximized, (handle, frameOf) =>
        {
            DialogOwner.Register(handle);

            try
            {
                Window? box = null;
                (double X, double Y)? offset = null;

                MessageBoxTestKit.WhenBoxOpens(window =>
                {
                    box = window;
                    WindowPlacementKit.Settle();
                    offset = frameOf(window);
                    window.Close();
                });

                _ = WpfTestHost.Await(new WorkbenchMessageBoxService().ShowAsync("A message that says something short.", "Box"));

                Assert.IsNotNull(box);
                Assert.IsNull(box.Owner, "A native owner is no WPF owner.");
                Assert.AreEqual(handle, new WindowInteropHelper(box).Owner, "The box is owned by the native window.");
                AssertCentered(offset!.Value.X, offset.Value.Y, "message box over a native owner, maximized: " + isOwnerMaximized);
            }
            finally
            {
                DialogOwner.Register(0);
            }
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADialogOfTheHost_IsCenteredOverAnOwnerThatTheCallerNames(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithWpfOwner(isOwnerMaximized, owner =>
        {
            (double x, double y) = ShowDialog(host => host.ShowModal(new TestDialog(), owner), owner, out Window? dialogOwner);

            Assert.AreSame(owner, dialogOwner);
            AssertCentered(x, y, "dialog over a named WPF owner, maximized: " + isOwnerMaximized);
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADialogOfTheHost_ThatNamesNoOwner_IsOwnedByTheRegisteredWpfWindowAndCenteredOverIt(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithWpfOwner(isOwnerMaximized, owner =>
        {
            DialogOwner.Register(new WindowInteropHelper(owner).Handle);

            try
            {
                (double x, double y) = ShowDialog(host => host.ShowModal(new TestDialog()), owner, out Window? dialogOwner);

                Assert.AreSame(owner, dialogOwner, "A dialog that names no owner is owned by the registered window, not only by its handle.");
                AssertCentered(x, y, "dialog over the registered WPF window, maximized: " + isOwnerMaximized);
            }
            finally
            {
                DialogOwner.Register(0);
            }
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADialogOfTheHost_OfANativeOwner_IsCenteredOverTheVisibleFrameOfTheOwner(bool isOwnerMaximized)
    {
        WpfTestHost.Run(() => WithNativeOwner(isOwnerMaximized, (handle, frameOf) =>
        {
            DialogOwner.Register(handle);

            try
            {
                (double X, double Y)? offset = null;
                Window? dialog = null;
                var model = new TestDialog();
                var timer = new DispatcherTimer(DispatcherPriority.Normal, WpfTestHost.Dispatcher) { Interval = TimeSpan.FromMilliseconds(40) };

                timer.Tick += (_, _) =>
                {
                    if (FindDialogWindow(except: null) is not { IsLoaded: true } window)
                        return;

                    timer.Stop();
                    dialog = window;
                    WindowPlacementKit.Settle();
                    offset = frameOf(window);
                    model.End();
                };

                timer.Start();

                _ = CreateHost().ShowModal(model);

                Assert.IsNotNull(dialog);
                Assert.IsNull(dialog.Owner, "A native owner is no WPF owner.");
                AssertCentered(offset!.Value.X, offset.Value.Y, "dialog over a native owner, maximized: " + isOwnerMaximized);
            }
            finally
            {
                DialogOwner.Register(0);
            }
        }));
    }

    private static (double X, double Y) ShowBox(WorkbenchMessageBoxService service, Window owner, out Window? boxOwner)
    {
        (double X, double Y)? offset = null;
        Window? box = null;

        MessageBoxTestKit.WhenBoxOpens(window =>
        {
            box = window;
            WindowPlacementKit.Settle();
            offset = WindowPlacementKit.CenterOffsetOfFrames(window, owner);
            window.Close();
        });

        _ = WpfTestHost.Await(service.ShowAsync("A message that says something short.", "Box"));

        Assert.IsNotNull(box);

        boxOwner = box.Owner;

        return offset!.Value;
    }

    private static (double X, double Y) ShowDialog(Func<DialogHost, bool> show, Window owner, out Window? dialogOwner)
    {
        (double X, double Y)? offset = null;
        Window? dialog = null;
        var timer = new DispatcherTimer(DispatcherPriority.Normal, WpfTestHost.Dispatcher) { Interval = TimeSpan.FromMilliseconds(40) };

        // The dialog is modal, so the test schedules what happens once it is on screen.
        timer.Tick += (_, _) =>
        {
            if (FindDialogWindow(owner) is not { IsLoaded: true } window)
                return;

            timer.Stop();
            dialog = window;
            WindowPlacementKit.Settle();
            offset = WindowPlacementKit.CenterOffsetOfFrames(window, owner);
            window.Close();
        };

        timer.Start();

        _ = show(CreateHost());

        Assert.IsNotNull(dialog);

        dialogOwner = dialog.Owner;

        return offset!.Value;
    }

    private static Window? FindDialogWindow(Window? except)
        => Application.Current.Windows.OfType<Window>().FirstOrDefault(window => window.IsVisible && !ReferenceEquals(window, except) && window.Content is TestView);

    private static DialogHost CreateHost()
    {
        var catalog = new DialogCatalog();

        _ = catalog.Add<TestDialog, TestView>();

        return new DialogHost(catalog, new DialogService(catalog.Locator, DialogHost.OwnerResolver, DialogHost.ServiceOptions));
    }

    private static void WithWpfOwner(bool isMaximized, Action<Window> body)
    {
        WindowPlacementKit.NativeRect work = WindowPlacementKit.GetMonitors()[0];

        var owner = new Window
        {
            Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
            Title = "Owner",
            Left = 0.0,
            Top = 0.0,
            Width = 200.0,
            Height = 200.0,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        try
        {
            owner.Show();
            WindowPlacementKit.MoveTo(owner, work.Left + (work.Width / 6), work.Top + (work.Height / 8), 640, 420);

            if (isMaximized)
                owner.WindowState = WindowState.Maximized;

            WindowPlacementKit.Settle();
            body(owner);
        }
        finally
        {
            owner.Close();
        }
    }

    // A window of the system frame that is no WPF window: WPF knows it by its handle only, as the main form of TombIDE.
    private static void WithNativeOwner(bool isMaximized, Action<nint, Func<Window, (double X, double Y)>> body)
    {
        WindowPlacementKit.NativeRect work = WindowPlacementKit.GetMonitors()[0];

        var source = new HwndSource(new HwndSourceParameters("Native owner")
        {
            WindowStyle = 0x00CF0000,
            PositionX = work.Left + (work.Width / 6),
            PositionY = work.Top + (work.Height / 8),
            Width = 640,
            Height = 420
        });

        try
        {
            _ = ShowWindow(source.Handle, isMaximized ? Maximize : ShowNoActivate);

            if (isMaximized)
                _ = ShowWindow(source.Handle, Maximize);

            WindowPlacementKit.Settle();

            body(source.Handle, window => WindowPlacementKit.CenterOffsetOfFrames(window, source.Handle));
        }
        finally
        {
            source.Dispose();
        }
    }

    private static T Require<T>(T? value)
        where T : class
        => value ?? throw new AssertFailedException("The window did not open.");

    private static (double X, double Y) Require((double X, double Y)? value)
        => value ?? throw new AssertFailedException("The window did not open.");

    private static void AssertCentered(double x, double y, string description)
    {
        Assert.AreEqual(0.0, x, Tolerance, "Horizontal center offset, " + description);
        Assert.AreEqual(0.0, y, Tolerance, "Vertical center offset, " + description);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(nint window, int command);

    private sealed class TestDialog : DialogViewModel
    {
        public void End()
            => RequestClose(true);
    }

    private sealed class TestView : DialogView
    {
        public TestView()
            => Content = new Border { Width = 320.0, Height = 180.0 };
    }
}
