using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using DarkUI.WPF.Extensions;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A dialog with the DarkUI window style opens centered over its owner: the center of its frame is the center of the frame of its owner, once the dialog has its final
/// size. The window system centers a window with the size it has before the template adds its frame and before the content is laid out, it does not center on an owner that is a native
/// window (one that only a handle names), and a maximized owner reports the rectangle that it restores to, so the style centers the dialog again when the layout is done.
/// </summary>
[TestClass]
public class DialogCenteringTests
{
    private const double Tolerance = 2.0;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASizeToContentDialog_IsCenteredOverItsOwner(bool isOwnerMaximized)
    {
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isOwnerMaximized, owner =>
        {
            Window dialog = CreateDialog(owner, new Border { Width = 320.0, Height = 180.0 });

            Show(dialog, "a WPF owner, maximized: " + isOwnerMaximized, owner);
        }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADialogOfANativeOwner_IsCenteredOverTheVisibleFrameOfTheOwner(bool isOwnerMaximized)
    {
        // The owner is a window that WPF does not know as a window of the dialog: only its handle names it, as it does a window that WPF has not shown. It has the system frame, which has invisible
        // resize borders that the rectangle of the window counts; the maximized owner reports the rectangle that it restores to.
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Native, isOwnerMaximized, owner =>
        {
            Window dialog = CreateDialog(owner: null, new Border { Width = 320.0, Height = 180.0 });

            new WindowInteropHelper(dialog).Owner = new WindowInteropHelper(owner).Handle;

            Show(dialog, "a native owner, maximized: " + isOwnerMaximized, owner);
        }));
    }

    [TestMethod]
    public void ADialogWhoseContentGrowsOnLoad_IsCenteredOverItsOwner()
    {
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isMaximized: false, owner =>
        {
            var content = new Border { Width = 320.0, Height = 120.0 };
            Window dialog = CreateDialog(owner, content);

            // A view that fills itself when it loads: the window has its first size from the empty view and its final size from the filled one.
            dialog.Loaded += (_, _) =>
            {
                content.Width = 520.0;
                content.Height = 360.0;
            };

            Show(dialog, "content that grows on load", owner, minimumWidth: 520);
        }));
    }

    [TestMethod]
    public void ADialogThatStartsElsewhere_IsLeftWhereItIs()
    {
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isMaximized: false, owner =>
        {
            Window dialog = CreateDialog(owner, new Border { Width = 320.0, Height = 180.0 });

            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Left = 40.0;
            dialog.Top = 60.0;

            dialog.Show();

            try
            {
                // Compared in physical pixels before and after, so the test holds at any display scale.
                WindowPlacementKit.NativeRect before = WindowPlacementKit.GetRect(dialog);

                WindowPlacementKit.Settle();

                WindowPlacementKit.NativeRect rect = WindowPlacementKit.GetRect(dialog);

                Assert.AreEqual(before.Left, rect.Left, Tolerance, "A window with a place of its own keeps it.");
                Assert.AreEqual(before.Top, rect.Top, Tolerance);
            }
            finally
            {
                dialog.Close();
            }
        }));
    }

    [TestMethod]
    public void AUserMoveAfterTheFirstIdle_IsNotCenteredAgain()
    {
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isMaximized: false, owner =>
        {
            Window dialog = CreateDialog(owner, new Border { Width = 320.0, Height = 180.0 });

            try
            {
                dialog.Show();
                WindowPlacementKit.Settle();

                // The end of a drag of the title bar sets the place of the window, as the code does here.
                dialog.Left += 120.0;
                dialog.Top += 80.0;

                WindowPlacementKit.NativeRect moved = WindowPlacementKit.GetRect(dialog);

                // A change of size after the first idle is what a re-centering would answer; the move alone is not answered by anything.
                dialog.Width += 60.0;
                WindowPlacementKit.Settle();

                WindowPlacementKit.NativeRect rect = WindowPlacementKit.GetRect(dialog);

                Assert.AreEqual(moved.Left, rect.Left, Tolerance, "A window that the user moved stays where the user put it.");
                Assert.AreEqual(moved.Top, rect.Top, Tolerance);
            }
            finally
            {
                dialog.Close();
            }
        }));
    }

    [TestMethod]
    public void AGrowthAfterTheFirstIdle_IsNotCenteredAgain()
    {
        // By design: a dialog does not jump after the user has seen it. The style pins the window to its content once, so a later growth of the view does not resize
        // the window; the size that a view or the user gives it later is the case, and the window grows from its corner.
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isMaximized: false, owner =>
        {
            Window dialog = CreateDialog(owner, new Border { Width = 320.0, Height = 180.0 });

            try
            {
                dialog.Show();
                WindowPlacementKit.Settle();

                WindowPlacementKit.NativeRect before = WindowPlacementKit.GetRect(dialog);

                dialog.Width = 520.0;
                dialog.Height = 360.0;
                WindowPlacementKit.Settle();

                WindowPlacementKit.NativeRect rect = WindowPlacementKit.GetRect(dialog);

                Assert.IsTrue(rect.Width > before.Width && rect.Height > before.Height, $"The window grew: {before} then {rect}.");
                Assert.AreEqual(before.Left, rect.Left, Tolerance, "The window keeps its corner while it grows.");
                Assert.AreEqual(before.Top, rect.Top, Tolerance);
            }
            finally
            {
                dialog.Close();
            }
        }));
    }

    [TestMethod]
    public void ASavedPositionSetWhenTheViewLoads_IsLeftWhereItIs()
    {
        // As WindowConfiguration restores a remembered position: the dialog starts over its owner, and when the view has loaded the startup location becomes a manual one and the window is moved to the remembered place.
        DarkUiTestHost.Run(() => WithOwner(OwnerKind.Wpf, isMaximized: false, owner =>
        {
            Window dialog = CreateDialog(owner, new Border { Width = 320.0, Height = 180.0 });

            dialog.Loaded += (_, _) =>
            {
                dialog.WindowStartupLocation = WindowStartupLocation.Manual;
                dialog.Left = 40.0;
                dialog.Top = 60.0;
            };

            try
            {
                dialog.Show();
                WindowPlacementKit.Settle();

                // The pixels that WPF places the window in: those of the desktop in a process that is aware of the display scale, those at 96 dpi in one that is not.
                DpiScale dpi = VisualTreeHelper.GetDpi(dialog);
                WindowPlacementKit.NativeRect rect = WindowPlacementKit.GetRectInOwnPixels(dialog);

                Assert.AreEqual(40.0 * dpi.DpiScaleX, rect.Left, Tolerance, $"The saved left is kept; dialog {rect}.");
                Assert.AreEqual(60.0 * dpi.DpiScaleY, rect.Top, Tolerance, $"The saved top is kept; dialog {rect}.");
            }
            finally
            {
                dialog.Close();
            }
        }));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public void ADialogOverAnOwnerThatIsNotOnScreen_IsCenteredWhereTheSystemCentersItWithItsFinalSize(bool isNativeOwner, bool isOwnerHidden)
    {
        // The style cannot center over an owner that is hidden or minimized, so the window keeps the place that the window system gives it with the size that it has before the pin: the
        // work area of the monitor for a minimized WPF owner, the restored place of the owner for a hidden one and for a native one. The shift by half the excess that the pin removes
        // still applies, so the window with its final size is centered on that place. The window system centers on the rectangle of the owner, with the invisible resize borders of a system frame.
        DarkUiTestHost.Run(() => WithOwner(isNativeOwner ? OwnerKind.Native : OwnerKind.Wpf, isMaximized: false, owner =>
        {
            WindowPlacementKit.NativeRect ownerFrame = WindowPlacementKit.GetRect(owner);

            if (isOwnerHidden)
                owner.Hide();
            else
                owner.WindowState = WindowState.Minimized;

            WindowPlacementKit.Settle();

            Window dialog = CreateDialog(isNativeOwner ? null : owner, new Border { Width = 320.0, Height = 180.0 });

            if (isNativeOwner)
                new WindowInteropHelper(dialog).Owner = new WindowInteropHelper(owner).Handle;

            try
            {
                dialog.Show();
                WindowPlacementKit.Settle();

                WindowPlacementKit.NativeRect rect = WindowPlacementKit.GetRect(dialog);
                WindowPlacementKit.NativeRect work = WindowPlacementKit.GetMonitors()[0];
                WindowPlacementKit.NativeRect expected = isNativeOwner || isOwnerHidden ? ownerFrame : work;
                string description = $"native owner: {isNativeOwner}, hidden: {isOwnerHidden}; dialog {rect}, expected place {expected}.";

                Assert.AreEqual(expected.CenterX, rect.CenterX, Tolerance, "Horizontal center, " + description);
                Assert.AreEqual(expected.CenterY, rect.CenterY, Tolerance, "Vertical center, " + description);
            }
            finally
            {
                dialog.Close();
            }
        }));
    }

    [TestMethod]
    public void TheShift_PutsTheCenterOfTheWindowOnTheCenterOfTheOwner_AndKeepsTheWindowOnTheWorkArea()
    {
        var workArea = new OwnerCentering.Frame(0, 0, 1920, 1080);
        var owner = new OwnerCentering.Frame(400, 300, 1000, 700);
        var window = new OwnerCentering.Frame(0, 0, 200, 100);

        Assert.AreEqual((600, 450), OwnerCentering.PlanShift(owner, window, workArea), "The window of 200 by 100 centers on the owner of 600 by 400.");

        var nearEdge = new OwnerCentering.Frame(1700, 900, 1900, 1100);

        Assert.AreEqual((920, 950), OwnerCentering.PlanShift(nearEdge, new OwnerCentering.Frame(0, 0, 1000, 100), workArea),
            "A window that would leave the work area is moved back onto it.");

        var huge = new OwnerCentering.Frame(0, 0, 3000, 2000);

        Assert.AreEqual((0, 0), OwnerCentering.PlanShift(owner, huge, workArea), "A window larger than the work area starts at its corner, so its title bar can be reached.");
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public void AMoveToAMonitorOfAnotherScale_IsFollowedByAMoveForTheNewSize(double scale)
    {
        // The window system resizes a per-monitor aware window when it crosses to a monitor of another scale, so the first move centers the old size and the second one the new size.
        // The scale is a fake one: the planning works in the pixels of the desktop and knows no scale.
        var placement = new FakePlacement(
            owner: new OwnerCentering.Frame(-2560, 476, -1024, 1392),
            workArea: new OwnerCentering.Frame(-2560, 476, 0, 2004),
            window: new OwnerCentering.Frame(100, 100, 100 + 320, 100 + 180),
            scaleAfterFirstMove: scale);

        Assert.IsTrue(OwnerCentering.Center(placement));

        Assert.AreEqual(placement.Owner.Left + (placement.Owner.Width / 2.0), placement.Window.Left + (placement.Window.Width / 2.0), 1.0, "Horizontal center, scale " + scale);
        Assert.AreEqual(placement.Owner.Top + (placement.Owner.Height / 2.0), placement.Window.Top + (placement.Window.Height / 2.0), 1.0, "Vertical center, scale " + scale);
        Assert.IsTrue(placement.Moves <= 2, "At most the move and the move for the new size.");
    }

    [TestMethod]
    public void ACenteredWindow_IsNotMoved()
    {
        var placement = new FakePlacement(
            owner: new OwnerCentering.Frame(100, 100, 700, 500),
            workArea: new OwnerCentering.Frame(0, 0, 1920, 1080),
            window: new OwnerCentering.Frame(300, 250, 500, 350),
            scaleAfterFirstMove: 1.0);

        Assert.IsTrue(OwnerCentering.Center(placement));
        Assert.AreEqual(0, placement.Moves);
    }

    private enum OwnerKind
    {
        Wpf,
        Native
    }

    private static void WithOwner(OwnerKind kind, bool isMaximized, Action<Window> body)
    {
        WindowPlacementKit.NativeRect work = WindowPlacementKit.GetMonitors()[0];

        // The native kind has the system frame of a window, with its invisible resize borders; the other has the frame that the style draws.
        var owner = new Window
        {
            Title = "Owner",
            Left = 0.0,
            Top = 0.0,
            Width = 200.0,
            Height = 200.0,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        if (kind == OwnerKind.Wpf)
            owner.Style = (Style)Application.Current.FindResource("CustomWindowStyle");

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

    private static Window CreateDialog(Window? owner, UIElement content)
    {
        return new Window
        {
            Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
            Title = "Dialog",
            Owner = owner,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = content,
            ShowInTaskbar = false,
            ShowActivated = false
        };
    }

    private static void Show(Window dialog, string description, Window owner, int minimumWidth = 0)
    {
        try
        {
            dialog.Show();
            WindowPlacementKit.Settle();

            Assert.IsTrue(WindowPlacementKit.GetRect(dialog).Width >= minimumWidth, "The dialog has its final size, so the test measures that.");
            (double x, double y) = WindowPlacementKit.CenterOffsetOfFrames(dialog, owner);

            Assert.AreEqual(0.0, x, Tolerance, $"Horizontal center offset, {description}; dialog {WindowPlacementKit.GetRect(dialog)}, owner frame {WindowPlacementKit.GetVisibleFrame(owner)}.");
            Assert.AreEqual(0.0, y, Tolerance, $"Vertical center offset, {description}; dialog {WindowPlacementKit.GetRect(dialog)}, owner frame {WindowPlacementKit.GetVisibleFrame(owner)}.");
        }
        finally
        {
            dialog.Close();
        }
    }

    private sealed class FakePlacement : OwnerCentering.IPlacement
    {
        private readonly OwnerCentering.Frame _workArea;
        private readonly double _scaleAfterFirstMove;

        public FakePlacement(OwnerCentering.Frame owner, OwnerCentering.Frame workArea, OwnerCentering.Frame window, double scaleAfterFirstMove)
        {
            Owner = owner;
            Window = window;
            _workArea = workArea;
            _scaleAfterFirstMove = scaleAfterFirstMove;
        }

        public OwnerCentering.Frame Owner { get; }

        public OwnerCentering.Frame Window { get; private set; }

        public int Moves { get; private set; }

        public bool TryGetOwner(out OwnerCentering.Frame owner, out OwnerCentering.Frame workArea)
        {
            owner = Owner;
            workArea = _workArea;

            return true;
        }

        public bool TryGetWindow(out OwnerCentering.Frame window)
        {
            window = Window;

            return true;
        }

        public void MoveBy(int dx, int dy)
        {
            Moves++;

            // The first move takes the window to the monitor of the owner, whose scale differs: the window keeps its corner and takes the size of that scale.
            int width = Moves == 1 ? (int)Math.Round(Window.Width * _scaleAfterFirstMove) : Window.Width;
            int height = Moves == 1 ? (int)Math.Round(Window.Height * _scaleAfterFirstMove) : Window.Height;

            Window = new OwnerCentering.Frame(Window.Left + dx, Window.Top + dy, Window.Left + dx + width, Window.Top + dy + height);
        }
    }
}
