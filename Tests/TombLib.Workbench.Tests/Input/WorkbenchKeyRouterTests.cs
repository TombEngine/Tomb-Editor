using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using System.Reflection;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;

namespace TombLib.Workbench.Tests.Input;

[TestClass]
public class WorkbenchKeyRouterTests
{
    private static readonly KeyStroke s_middleButton = new(KeyCode.MouseMiddle, KeyModifiers.None);

    [TestMethod]
    public void PreviewKeyDown_RunsAGlobalCommandFromANonEditorControl()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            kit.Focus.IsEditorFocused = false;

            KeyEventArgs e = KeyDown(window, Key.F5);

            window.RaiseEvent(e);

            Assert.IsTrue(e.Handled, "The stroke is consumed, so the control that has the focus does not see it.");
            Assert.AreEqual(1, kit.RunsOf("build.run"));
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_LetsAnEditorCommandThroughOutsideAnEditorAndRunsItInsideOne()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            kit.Focus.IsEditorFocused = false;

            KeyEventArgs outside = KeyDown(window, Key.F6);

            window.RaiseEvent(outside);

            Assert.IsFalse(outside.Handled, "A text box beside the editor keeps its key.");
            Assert.AreEqual(0, kit.RunsOf("edit.comment"));

            kit.Focus.IsEditorFocused = true;

            KeyEventArgs inside = KeyDown(window, Key.F6);

            window.RaiseEvent(inside);

            Assert.IsTrue(inside.Handled);
            Assert.AreEqual(1, kit.RunsOf("edit.comment"));
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_LetsAnUnavailableCommandFallThroughToTheControl()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            kit.Focus.IsEditorFocused = true;
            kit.EditorCommandAvailable = false;

            KeyEventArgs e = KeyDown(window, Key.F7);

            window.RaiseEvent(e);

            Assert.IsFalse(e.Handled);
            Assert.AreEqual(0, kit.RunsOf("edit.cut"));
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_IgnoresAKeyNoCommandIsBoundTo()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            foreach (Key key in new[] { Key.F12, Key.Tab, Key.LeftAlt, Key.F10, Key.Down, Key.Escape })
            {
                KeyEventArgs e = KeyDown(window, key);

                window.RaiseEvent(e);

                Assert.IsFalse(e.Handled, $"{key} keeps its normal route (menus, text boxes, focus movement).");
            }
        }));
    }

    [TestMethod]
    public void Attach_RoutesAFloatingWindowToTheSameBindingsUntilItIsDetached()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var floating = CreateWindow();

            try
            {
                IDisposable attachment = router.Attach(floating);

                KeyEventArgs routed = KeyDown(floating, Key.F5);

                floating.RaiseEvent(routed);

                Assert.IsTrue(routed.Handled, "A floating window has input of its own, so it feeds the same bindings.");
                Assert.AreEqual(1, kit.RunsOf("build.run"));

                attachment.Dispose();

                KeyEventArgs detached = KeyDown(floating, Key.F5);

                floating.RaiseEvent(detached);

                Assert.IsFalse(detached.Handled);
                Assert.AreEqual(1, kit.RunsOf("build.run"));
            }
            finally
            {
                floating.Close();
            }

        }));
    }

    [TestMethod]
    public void AttachFloatingWindows_RoutesTheKeysOfADockWindowAndRunsTheDutyOfTheHost()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var anchorable = new LayoutAnchorable { Title = "Problems", Content = new TextBox() };
            var pane = new LayoutAnchorablePane(anchorable);
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(pane) } };
            var hostWindow = new Window { Content = manager, Width = 200, Height = 200, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
            var withDuty = new List<Window>();

            try
            {
                hostWindow.Show();
                router.AttachFloatingWindows(manager, withDuty.Add);

                anchorable.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(1, withDuty.Count, "The host duty (the modeless keyboard interop) runs once for the floating window.");

                Window floating = withDuty[0];
                KeyEventArgs e = KeyDown(floating, Key.F5);

                floating.RaiseEvent(e);

                Assert.IsTrue(e.Handled, "A key pressed in a floating dock window reaches the bindings of the workbench.");
                Assert.AreEqual(1, kit.RunsOf("build.run"));
            }
            finally
            {
                manager.DockAllFloatingWindows();
                hostWindow.Close();
            }
        }));
    }

    [TestMethod]
    public void AttachFloatingWindows_AttachesARestoredFloatingWindowExactlyOnce()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var anchorable = new LayoutAnchorable { Title = "Problems", ContentId = "problems", Content = new TextBox() };
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(new LayoutAnchorablePane(anchorable)) } };
            var hostWindow = new Window { Content = manager, Width = 200, Height = 200, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
            var withDuty = new List<Window>();

            try
            {
                hostWindow.Show();
                router.AttachFloatingWindows(manager, withDuty.Add);

                anchorable.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(1, withDuty.Count);

                // A restored layout brings the window back and AvalonDock raises no creation event for it.
                var writer = new StringWriter();

                new XmlLayoutSerializer(manager).Serialize(writer);
                manager.DockAllFloatingWindows();
                withDuty.Clear();

                var serializer = new XmlLayoutSerializer(manager);

                serializer.LayoutSerializationCallback += (_, e) => e.Content = new TextBox();
                serializer.Deserialize(new StringReader(writer.ToString()));

                WpfTestHost.WaitUntil(() => withDuty.Count > 0, "the restored floating window to be loaded");
                WpfTestHost.Flush();

                Assert.AreEqual(1, withDuty.Count, "The restored window gets the host duty (the modeless keyboard interop) once, from this one mechanism.");
                Assert.IsTrue(manager.FloatingWindows.Contains(withDuty[0]));

                IDisposable first = router.Attach(withDuty[0]);

                Assert.AreSame(first, router.Attach(withDuty[0]), "A second wiring of the same window, from a hook of the presenter, attaches nothing again.");

                KeyEventArgs e = KeyDown(withDuty[0], Key.F5);

                withDuty[0].RaiseEvent(e);

                Assert.IsTrue(e.Handled);
                Assert.AreEqual(1, kit.RunsOf("build.run"), "One press runs the command once.");
            }
            finally
            {
                manager.DockAllFloatingWindows();
                hostWindow.Close();
            }
        }));
    }

    [TestMethod]
    public void AttachFloatingWindows_StopsWhenItsHandleIsDisposedAndAfterTheRouterIsDisposed()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var first = new LayoutAnchorable { Title = "Problems", Content = new TextBox() };
            var second = new LayoutAnchorable { Title = "Output", Content = new TextBox() };
            var third = new LayoutAnchorable { Title = "Search", Content = new TextBox() };
            var pane = new LayoutAnchorablePane(first);
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(pane) } };

            pane.Children.Add(second);
            pane.Children.Add(third);
            var hostWindow = new Window { Content = manager, Width = 200, Height = 200, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };
            var withDuty = new List<Window>();

            try
            {
                hostWindow.Show();

                IDisposable observation = router.AttachFloatingWindows(manager, withDuty.Add);

                first.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(1, withDuty.Count);

                observation.Dispose();
                observation.Dispose();
                second.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(1, withDuty.Count, "A window that appears after the handle was disposed is no concern of the router.");

                // The same must hold when the router is disposed and the docking manager lives on.
                IDisposable again = router.AttachFloatingWindows(manager, withDuty.Add);
                int beforeDispose = withDuty.Count;

                router.Dispose();

                third.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(beforeDispose, withDuty.Count, "A floating window after the router was disposed throws nothing and attaches nothing.");

                again.Dispose();
            }
            finally
            {
                manager.DockAllFloatingWindows();
                hostWindow.Close();
            }
        }));
    }

    [TestMethod]
    public void Dispose_DetachesEveryScope()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            router.Dispose();

            KeyEventArgs e = KeyDown(window, Key.F5);

            window.RaiseEvent(e);

            Assert.IsFalse(e.Handled);
            Assert.AreEqual(0, kit.RunsOf("build.run"));
            Assert.ThrowsException<ObjectDisposedException>(() => router.Attach(window));
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_BuffersAChordAndEscapeAbandonsIt()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs first = KeyDown(window, Key.F9);

            window.RaiseEvent(first);

            Assert.IsTrue(first.Handled);
            Assert.IsTrue(kit.Keys.HasPendingChord);

            KeyEventArgs escape = KeyDown(window, Key.Escape);

            window.RaiseEvent(escape);

            Assert.IsTrue(escape.Handled, "Escape is consumed while it abandons a chord.");
            Assert.IsFalse(kit.Keys.HasPendingChord);

            KeyEventArgs second = KeyDown(window, Key.F10);

            window.RaiseEvent(second);

            Assert.IsFalse(second.Handled, "The chord is gone, so the second stroke is nobody's.");
            Assert.AreEqual(0, kit.RunsOf("view.open"));
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_EscapePressedWhileAnAccentIsPending_StillAbandonsTheChord()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(KeyDown(window, Key.F9));

            Assert.IsTrue(kit.Keys.HasPendingChord);

            // WPF reports a key pressed after an unfinished accent (a dead key such as ^) as Key.DeadCharProcessed, with the real key behind it.
            KeyEventArgs escape = KeyDown(window, Key.Escape);

            MarkDeadCharProcessed(escape);

            Assert.AreEqual(Key.DeadCharProcessed, escape.Key);

            window.RaiseEvent(escape);

            Assert.IsTrue(escape.Handled, "Escape after an accent is still Escape.");
            Assert.IsFalse(kit.Keys.HasPendingChord);
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_CompletesAChordAcrossTwoPresses()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(KeyDown(window, Key.F9));

            KeyEventArgs second = KeyDown(window, Key.F10);

            window.RaiseEvent(second);

            Assert.IsTrue(second.Handled);
            Assert.AreEqual(1, kit.RunsOf("view.open"));
        }));
    }

    [TestMethod]
    public void MouseDown_RunsTheCommandOfAMouseGesture()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Middle)
            {
                RoutedEvent = Mouse.MouseDownEvent,
                Source = window
            };

            window.RaiseEvent(e);

            Assert.IsTrue(e.Handled);
            Assert.AreEqual(1, kit.RunsOf("view.middle"));
        }, extra: [WorkbenchKeyBinding.Create("view.middle", KeyScope.Global, s_middleButton)]));
    }

    private static void WithRouter(Action<KeyTestKit, WorkbenchKeyRouter, Window> test, IEnumerable<WorkbenchKeyBinding>? extra = null)
    {
        var kit = new KeyTestKit();

        kit.CreateAsync(extra: extra).GetAwaiter().GetResult();

        var window = CreateWindow();
        var router = new WorkbenchKeyRouter(kit.Keys);

        try
        {
            router.Attach(window);
            test(kit, router, window);
        }
        finally
        {
            router.Dispose();
            window.Close();
        }
    }

    private static Window CreateWindow()
    {
        var window = new Window
        {
            Width = 50,
            Height = 50,
            Left = -10000,
            Top = -10000,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None
        };

        window.Show();

        return window;
    }

    // KeyEventArgs has no public way to mark a press as made while an accent is pending; the Toolkit tests use the same internal method.
    private static void MarkDeadCharProcessed(KeyEventArgs e)
    {
        MethodInfo method = typeof(KeyEventArgs).GetMethod("MarkDeadCharProcessed", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("The internals of WPF KeyEventArgs changed.");

        method.Invoke(e, null);
    }

    private static KeyEventArgs KeyDown(Window window, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(window) ?? throw new InvalidOperationException("The window has no presentation source.");

        return new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
    }
}
