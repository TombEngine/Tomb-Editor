using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The floating toolbox is a window of its own over the viewport, because a native surface covers everything that WPF draws in the same window. It must act as a part of the window of the
/// viewport all the same: it stays while the user works in another window, and no other window lies between the two or below it.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FloatingToolboxTests
{
    private const uint NextWindow = 2;
    private const uint OwnerWindow = 4;
    private const int ExtendedStyleIndex = -20;
    private const int TopmostStyle = 0x8;

    [TestMethod]
    public void TheToolboxStaysWhileAnotherWindowIsActive_AndIsNotOnTopOfIt()
        => Run((owner, toolbox) =>
        {
            toolbox.IsShown = true;
            ElementKit.Settle();
            AssertOverItsWindow(owner, toolbox);

            Window other = Show(new Window { Title = "Other", Width = 300, Height = 200, Left = 60, Top = 60 });

            try
            {
                Assert.IsTrue(other.Activate());
                ElementKit.Settle();

                Assert.IsFalse(owner.IsActive);
                AssertOverItsWindow(owner, toolbox);

                Assert.IsTrue(owner.Activate());
                ElementKit.Settle();
                AssertOverItsWindow(owner, toolbox);
            }
            finally
            {
                other.Close();
            }
        });

    [TestMethod]
    public void AToolboxThatAppearsWhileAnotherWindowIsActive_AppearsBehindThatWindow()
        => Run((owner, toolbox) =>
        {
            Window other = Show(new Window { Title = "Other", Width = 300, Height = 200, Left = 60, Top = 60 });

            try
            {
                Assert.IsTrue(other.Activate());
                ElementKit.Settle();

                toolbox.IsShown = true;

                AssertOverItsWindow(owner, toolbox);
                Assert.AreEqual("Other, Toolbox, Owner", Order(owner, toolbox, other));
            }
            finally
            {
                other.Close();
            }
        });

    [TestMethod]
    public void AWindowThatBelongsToTheSameWindow_CoversTheToolbox()
        => Run((owner, toolbox) =>
        {
            Window panel = Show(new Window { Title = "Other", Owner = owner, Width = 300, Height = 200, Left = 60, Top = 60 });

            try
            {
                Assert.IsTrue(owner.Activate());
                toolbox.IsShown = true;

                Assert.AreEqual("Other, Toolbox, Owner", Order(owner, toolbox, panel));
            }
            finally
            {
                panel.Close();
            }
        });

    [TestMethod]
    public void AMinimizedWindowTakesItsToolboxAlong()
        => Run((owner, toolbox) =>
        {
            toolbox.IsShown = true;
            ElementKit.Settle();

            owner.WindowState = WindowState.Minimized;
            ElementKit.Settle();
            Assert.IsFalse(toolbox.IsOpen);

            owner.WindowState = WindowState.Normal;
            ElementKit.Settle();
            AssertOverItsWindow(owner, toolbox);
        });

    [TestMethod]
    public void AClickBringsTheWindowToTheFront_ButDoesNothingWhileADialogHoldsTheWindow()
        => Run((owner, toolbox) =>
        {
            toolbox.IsShown = true;
            ElementKit.Settle();

            Window other = Show(new Window { Title = "Other", Width = 300, Height = 200, Left = 60, Top = 60 });
            IntPtr handle = new WindowInteropHelper(owner).Handle;

            try
            {
                Assert.IsTrue(other.Activate());
                ElementKit.Settle();

                _ = EnableWindow(handle, false);
                Assert.IsTrue(Click(toolbox), "The click does not reach the tools.");
                Assert.IsFalse(owner.IsActive);

                _ = EnableWindow(handle, true);
                Assert.IsFalse(Click(toolbox), "The click reaches the tools.");
                ElementKit.Settle();
                Assert.IsTrue(owner.IsActive);
            }
            finally
            {
                other.Close();
            }
        });

    [TestMethod]
    public void TheDotsOfTheGripTakeTheBorderColorOfTheTheme()
        => Run((_, toolbox) =>
        {
            try
            {
                toolbox.IsShown = true;

                // In a light theme too, and after the theme was changed under an open toolbox.
                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.Black })
                {
                    ThemeManager.Apply(theme);
                    ElementKit.Settle();

                    var dots = (GeometryDrawing)((DrawingBrush)Find<Rectangle>(Find<Thumb>(toolbox.Child)!)!.Fill).Drawing;

                    Assert.AreEqual(((SolidColorBrush)Application.Current.FindResource("Brush_Border")).Color, ((SolidColorBrush)dots.Brush).Color, theme.ToString());
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

    private static T? Find<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if ((child as T ?? Find<T>(child)) is { } found)
                return found;
        }

        return null;
    }

    [TestMethod]
    public void AChangeOfTheScale_OpensTheToolboxAgain()
        => Run((owner, toolbox) =>
        {
            int openings = 0;

            toolbox.IsShown = true;
            ElementKit.Settle();
            toolbox.Opened += (_, _) => openings++;
            RaiseDpiChanged(owner);
            ElementKit.Settle();

            Assert.AreEqual(1, openings, "A popup takes the scale of the screen when it opens.");
            AssertOverItsWindow(owner, toolbox);

            toolbox.IsShown = false;
            RaiseDpiChanged(owner);
            ElementKit.Settle();

            Assert.IsFalse(toolbox.IsOpen);
        });

    [TestMethod]
    public void AMenuWithIconsThatOpensForTheFirstTime_LeavesTheToolboxOpen()
        => Run((owner, toolbox) =>
        {
            var picture = new WriteableBitmap(16, 16, 96.0, 96.0, PixelFormats.Bgra32, null);
            var menu = new MenuItem { Header = "File", Items = { new MenuItem { Header = "New", Icon = new Image { Source = picture } } } };
            int events = 0;
            int openings = 0;

            ((Border)owner.Content).Child = new Menu { Items = { menu } };
            toolbox.IsShown = true;
            ElementKit.Settle();
            owner.DpiChanged += (_, _) => events++;
            toolbox.Opened += (_, _) => openings++;
            menu.IsSubmenuOpen = true;
            ElementKit.Settle();

            Assert.IsTrue(events > 0, "The icon tells the window about a scale.");
            Assert.AreEqual(0, openings, "It was not closed and opened again.");
            AssertOverItsWindow(owner, toolbox);

            menu.IsSubmenuOpen = false;
        });

    private static void RaiseDpiChanged(Window window)
        => window.RaiseEvent((DpiChangedEventArgs)Activator.CreateInstance(
            typeof(DpiChangedEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            [new DpiScale(1.0, 1.0), new DpiScale(1.5, 1.5), Window.DpiChangedEvent, window],
            null)!);

    private static void Run(Action<Window, FloatingToolbox> test) => DarkUiTestHost.Run(() =>
    {
        var viewport = new Border();
        Window owner = Show(new Window { Title = "Owner", Width = 500, Height = 400, Left = 20, Top = 20, Content = viewport });
        var toolbox = new FloatingToolbox(viewport, new TextBlock { Text = "Tools" });

        try
        {
            // The toolbox learns its window when the viewport is loaded, which has happened already.
            viewport.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            _ = owner.Activate();
            ElementKit.Settle();
            test(owner, toolbox);
        }
        finally
        {
            toolbox.Dispose();
            owner.Close();
        }
    });

    private static Window Show(Window window)
    {
        window.ShowInTaskbar = false;
        window.Show();
        ElementKit.Settle();

        return window;
    }

    private static bool Click(FloatingToolbox toolbox)
    {
        var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent };

        toolbox.Child.RaiseEvent(press);

        return press.Handled;
    }

    private static void AssertOverItsWindow(Window owner, FloatingToolbox toolbox)
    {
        Assert.IsTrue(toolbox.IsOpen);
        Assert.AreEqual(new WindowInteropHelper(owner).Handle, GetWindow(HandleOf(toolbox), OwnerWindow), "The toolbox belongs to the window.");
        Assert.AreEqual(0, GetWindowLong(HandleOf(toolbox), ExtendedStyleIndex) & TopmostStyle, "The toolbox is not on top of all windows.");
    }

    private static IntPtr HandleOf(FloatingToolbox toolbox)
        => ((HwndSource)PresentationSource.FromVisual(toolbox.Child)).Handle;

    // The names of the three windows, from the front to the back. Read right after the toolbox opened: Wine without a window manager reorders windows later on its own.
    private static string Order(Window owner, FloatingToolbox toolbox, Window other)
    {
        var names = new Dictionary<IntPtr, string>
        {
            [new WindowInteropHelper(owner).Handle] = "Owner",
            [HandleOf(toolbox)] = "Toolbox",
            [new WindowInteropHelper(other).Handle] = "Other"
        };

        var order = new List<string>();

        for (IntPtr window = GetTopWindow(IntPtr.Zero); window != IntPtr.Zero; window = GetWindow(window, NextWindow))
        {
            if (names.TryGetValue(window, out string? name))
                order.Add(name);
        }

        return string.Join(", ", order);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetTopWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool enable);
}
