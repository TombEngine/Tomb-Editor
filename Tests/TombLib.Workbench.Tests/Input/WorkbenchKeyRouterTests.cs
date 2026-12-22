using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.IO;
using System.Reflection;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using TestSupport;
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
    public void AttachFloatingWindows_RoutesTheKeysOfADockWindow()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var anchorable = new LayoutAnchorable { Title = "Problems", Content = new TextBox() };
            var pane = new LayoutAnchorablePane(anchorable);
            var manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(pane) } };
            var hostWindow = new Window { Content = manager, Width = 200, Height = 200, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                hostWindow.Show();
                router.AttachFloatingWindows(manager);

                anchorable.Float();
                WpfTestHost.Flush();

                Window floating = manager.FloatingWindows.Single();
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

            try
            {
                hostWindow.Show();
                router.AttachFloatingWindows(manager);

                anchorable.Float();
                WpfTestHost.Flush();

                Assert.AreEqual(1, manager.FloatingWindows.Count());

                // A restored layout brings the window back and AvalonDock raises no creation event for it.
                var writer = new StringWriter();

                new XmlLayoutSerializer(manager).Serialize(writer);
                manager.DockAllFloatingWindows();

                var serializer = new XmlLayoutSerializer(manager);

                serializer.LayoutSerializationCallback += (_, e) => e.Content = new TextBox();
                serializer.Deserialize(new StringReader(writer.ToString()));

                WpfTestHost.WaitUntil(() => manager.FloatingWindows.Any(static window => window.IsLoaded), "the restored floating window to be loaded");
                WpfTestHost.Flush();

                Window restored = manager.FloatingWindows.Single();

                KeyEventArgs e = KeyDown(restored, Key.F5);

                restored.RaiseEvent(e);

                Assert.IsTrue(e.Handled, "The restored window was attached without any explicit wiring.");
                Assert.AreEqual(1, kit.RunsOf("build.run"), "One press runs the command once.");

                IDisposable first = router.Attach(restored);

                Assert.AreSame(first, router.Attach(restored), "A second wiring of the same window, from a hook of the presenter, attaches nothing again.");

                KeyEventArgs second = KeyDown(restored, Key.F5);

                restored.RaiseEvent(second);

                Assert.AreEqual(2, kit.RunsOf("build.run"), "The second press runs the command once more, not twice.");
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

            try
            {
                hostWindow.Show();

                IDisposable observation = router.AttachFloatingWindows(manager);

                first.Float();
                WpfTestHost.Flush();

                Window firstWindow = manager.FloatingWindows.Single();
                KeyEventArgs attached = KeyDown(firstWindow, Key.F5);

                firstWindow.RaiseEvent(attached);

                Assert.IsTrue(attached.Handled);

                observation.Dispose();
                observation.Dispose();
                second.Float();
                WpfTestHost.Flush();

                Window secondWindow = manager.FloatingWindows.Single(candidate => candidate != firstWindow);
                KeyEventArgs unattached = KeyDown(secondWindow, Key.F5);

                secondWindow.RaiseEvent(unattached);

                Assert.IsFalse(unattached.Handled, "A window that appears after the handle was disposed is no concern of the router.");

                // The same must hold when the router is disposed and the docking manager lives on.
                IDisposable again = router.AttachFloatingWindows(manager);

                router.Dispose();

                third.Float();
                WpfTestHost.Flush();

                Window thirdWindow = manager.FloatingWindows.Single(candidate => candidate != firstWindow && candidate != secondWindow);
                KeyEventArgs afterDispose = KeyDown(thirdWindow, Key.F5);

                thirdWindow.RaiseEvent(afterDispose);

                Assert.IsFalse(afterDispose.Handled, "A floating window after the router was disposed throws nothing and attaches nothing.");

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
    public void PreviewKeyDown_RunsAHeldKeyOnceByDefault()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(Synthetic(window, Key.F5));

            KeyEventArgs repeat = Synthetic(window, Key.F5, isRepeat: true);

            window.RaiseEvent(repeat);

            Assert.AreEqual(1, kit.RunsOf("build.run"), "The repeat of a held key does not run the command again.");
            Assert.IsTrue(repeat.Handled, "The repeat of a consumed press stays consumed, so a control does not act on it.");
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_RunsAHeldKeyAgainWhenTheOptionsDoNotIgnoreAutoRepeat()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(Synthetic(window, Key.F5));

            KeyEventArgs repeat = Synthetic(window, Key.F5, isRepeat: true);

            window.RaiseEvent(repeat);
            window.RaiseEvent(Synthetic(window, Key.F5, isRepeat: true));

            Assert.AreEqual(3, kit.RunsOf("build.run"), "Every repeat of the held key runs the command.");
            Assert.IsTrue(repeat.Handled);
        }, options: new KeyDownHandlingOptions { IgnoreAutoRepeat = false }));
    }

    [TestMethod]
    public void PreviewKeyDown_DoesNotTakeAnAltGrPressForACtrlAltBindingByDefault()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            BindCtrlAltE(kit);

            KeyEventArgs altGr = Synthetic(window, Key.E, altGr: true);

            window.RaiseEvent(altGr);

            Assert.AreEqual(0, kit.RunsOf("tab.back"), "AltGr types a character, so it is no Ctrl+Alt binding.");
            Assert.IsFalse(altGr.Handled, "The control gets the character.");

            KeyEventArgs genuine = Synthetic(window, Key.E, ModifierKeys.Control | ModifierKeys.Alt);

            window.RaiseEvent(genuine);

            Assert.AreEqual(1, kit.RunsOf("tab.back"), "A left Control and a left Alt key are a genuine Ctrl+Alt chord.");
            Assert.IsTrue(genuine.Handled);
        }));
    }

    [TestMethod]
    public void PreviewKeyDown_LetsACtrlAltBindingRunOnAnAltGrPressWhenTheOptionsDoNotIgnoreAltGr()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            BindCtrlAltE(kit);

            KeyEventArgs altGr = Synthetic(window, Key.E, altGr: true);

            window.RaiseEvent(altGr);

            Assert.AreEqual(1, kit.RunsOf("tab.back"), "A host that binds Ctrl+Alt on purpose gets the AltGr press as that chord.");
            Assert.IsTrue(altGr.Handled);
        }, options: new KeyDownHandlingOptions { IgnoreAltGr = false }));
    }

    [TestMethod]
    public void PreviewKeyDown_TakesNullOptionsAsTheDefaultOptions()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(Synthetic(window, Key.F5));
            window.RaiseEvent(Synthetic(window, Key.F5, isRepeat: true));

            Assert.AreEqual(1, kit.RunsOf("build.run"));
        }, options: null));
    }

    [TestMethod]
    public void Gate_SeesEveryKeyDownAndLetsADispatchDecisionRunTheCommand()
    {
        var gate = new TestGate(static _ => KeyGateDecision.Dispatch);

        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs bound = KeyDown(window, Key.F5);
            KeyEventArgs unbound = KeyDown(window, Key.F12);

            window.RaiseEvent(bound);
            window.RaiseEvent(unbound);

            CollectionAssert.AreEqual(new[] { Key.F5, Key.F12 }, gate.Seen, "A key that no command is bound to reaches the gate too.");
            Assert.IsTrue(bound.Handled);
            Assert.IsFalse(unbound.Handled);
            Assert.AreEqual(1, kit.RunsOf("build.run"));
        }, gate: gate));
    }

    [TestMethod]
    public void Gate_IgnoreDispatchesNothingAndLeavesTheKeyToTheControl()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs e = KeyDown(window, Key.F5);

            window.RaiseEvent(e);

            Assert.AreEqual(0, kit.RunsOf("build.run"));
            Assert.IsFalse(e.Handled, "A control that has the focus gets the key.");
        }, gate: new TestGate(static _ => KeyGateDecision.Ignore)));
    }

    [TestMethod]
    public void Gate_HandleConsumesTheKeyAndDispatchesNothing()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs bound = KeyDown(window, Key.F5);
            KeyEventArgs unbound = KeyDown(window, Key.F12);

            window.RaiseEvent(bound);
            window.RaiseEvent(unbound);

            Assert.AreEqual(0, kit.RunsOf("build.run"), "The command of a consumed key does not run.");
            Assert.IsTrue(bound.Handled);
            Assert.IsTrue(unbound.Handled, "A consumed key reaches no control, whether or not a command is bound to it.");
        }, gate: new TestGate(static _ => KeyGateDecision.Handle)));
    }

    [TestMethod]
    public void Gate_DispatchAndHandleConsumesAKeyThatNoCommandIsBoundTo()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs bound = KeyDown(window, Key.F5);
            KeyEventArgs unbound = KeyDown(window, Key.F12);

            window.RaiseEvent(bound);
            window.RaiseEvent(unbound);

            Assert.AreEqual(1, kit.RunsOf("build.run"), "The key is dispatched first.");
            Assert.IsTrue(bound.Handled);
            Assert.IsTrue(unbound.Handled, "The key is consumed although nothing ran.");
        }, gate: new TestGate(static _ => KeyGateDecision.DispatchAndHandle)));
    }

    [TestMethod]
    public void Gate_DispatchAndPassOnRunsTheCommandAndLeavesTheKeyToTheControl()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var control = new TextBox();
            int seenByControl = 0;

            window.Content = control;
            control.PreviewKeyDown += (_, _) => seenByControl++;

            KeyEventArgs bound = KeyDown(window, Key.F5);
            KeyEventArgs unbound = KeyDown(window, Key.F12);

            control.RaiseEvent(bound);
            control.RaiseEvent(unbound);

            Assert.AreEqual(1, kit.RunsOf("build.run"), "The command ran.");
            Assert.IsFalse(bound.Handled, "The key is not consumed because its command ran.");
            Assert.IsFalse(unbound.Handled);
            Assert.AreEqual(2, seenByControl, "The control sees both keys.");
        }, gate: new TestGate(static _ => KeyGateDecision.DispatchAndPassOn)));
    }

    [TestMethod]
    public void OneKeyMessageThatRaisesItsEventsInSeveralWindows_RunsItsCommandOnce_AndReachesEveryControl()
    {
        var gate = new TestGate(static _ => KeyGateDecision.DispatchAndPassOn);

        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            Window floating = CreateWindow();

            try
            {
                router.Attach(floating);

                // The key of a hosted native window: WPF raises it for the window that hosts it, and the hosted window raises it again where the focus is.
                int reached = 0;

                floating.PreviewKeyDown += (_, _) => reached++;

                for (int press = 1; press <= 2; press++)
                {
                    AnnounceMessage(WmKeyDown);
                    window.RaiseEvent(KeyDown(window, Key.F5));
                    floating.RaiseEvent(KeyDown(floating, Key.F5));
                    Assert.AreEqual(press, kit.RunsOf("build.run"), "One press, one run; the next press, also a repeat of a held key, runs again.");
                    Assert.AreEqual(press, reached, "The control that has the focus still gets the key.");
                }
            }
            finally
            {
                floating.Close();
            }
        }, gate: gate));
    }

    [TestMethod]
    public void AKeyWhoseRouteHandlesOtherKeysBeforeItReturns_IsNotRoutedAgain()
    {
        Window? host = null;

        // As a command that shows a dialog: another key goes down and up before the route of the first one is through.
        var gate = new TestGate(e =>
        {
            if (e.Key == Key.F5)
            {
                AnnounceMessage(WmKeyDown);
                host!.RaiseEvent(KeyDown(host, Key.F12));
                AnnounceMessage(WmKeyUp);
            }

            return KeyGateDecision.DispatchAndPassOn;
        });

        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            host = window;

            AnnounceMessage(WmKeyDown);
            window.RaiseEvent(KeyDown(window, Key.F5));
            window.RaiseEvent(KeyDown(window, Key.F5));

            Assert.AreEqual(1, kit.RunsOf("build.run"));
        }, gate: gate));
    }

    [TestMethod]
    public void Gate_DispatchAndPassOnStillConsumesEveryStrokeOfAChord()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            KeyEventArgs first = KeyDown(window, Key.F9);

            window.RaiseEvent(first);

            Assert.IsTrue(first.Handled, "The first stroke of a chord belongs to the chord.");

            KeyEventArgs second = KeyDown(window, Key.F10);

            window.RaiseEvent(second);

            Assert.AreEqual(1, kit.RunsOf("view.open"));
            Assert.IsTrue(second.Handled, "The stroke that completed the chord and ran its command is the chord's too, so it does not also act in the control.");

            KeyEventArgs single = KeyDown(window, Key.F5);

            window.RaiseEvent(single);

            Assert.IsFalse(single.Handled, "A key with no chord in progress goes on after its command ran.");
        }, gate: new TestGate(static _ => KeyGateDecision.DispatchAndPassOn)));
    }

    [TestMethod]
    public void Gate_DecidesForEveryAttachedWindow_AndNotForAKeyUp()
    {
        var gate = new TestGate(static e => e.Key == Key.F5 ? KeyGateDecision.Handle : KeyGateDecision.Dispatch);

        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            var floating = CreateWindow();

            try
            {
                router.Attach(floating);

                KeyEventArgs blocked = KeyDown(floating, Key.F5);
                KeyEventArgs allowed = KeyDown(floating, Key.F8);

                floating.RaiseEvent(blocked);
                floating.RaiseEvent(allowed);
                floating.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(floating)!, Environment.TickCount, Key.F5) { RoutedEvent = Keyboard.PreviewKeyUpEvent });

                Assert.IsTrue(blocked.Handled);
                Assert.AreEqual(0, kit.RunsOf("build.run"));
                Assert.AreEqual(1, kit.RunsOf("view.problems"));
                CollectionAssert.AreEqual(new[] { Key.F5, Key.F8 }, gate.Seen, "The gate sees the key-down events of the floating window, and no key-up event.");
            }
            finally
            {
                floating.Close();
            }
        }, gate: gate));
    }

    [TestMethod]
    public void PreviewKeyDown_EscapeAbandonsAChordWhileAnAccentIsPending()
    {
        WpfTestHost.Run(() => WithRouter((kit, router, window) =>
        {
            window.RaiseEvent(KeyDown(window, Key.F9));

            Assert.IsTrue(kit.Keys.HasPendingChord);

            // While an accent is pending WPF reports every key as Key.DeadCharProcessed and carries the real key in DeadCharProcessedKey.
            KeyEventArgs escape = SyntheticKeyEvents.KeyDown(PresentationSource.FromVisual(window)!, Key.Escape, isDeadKey: true);

            Assert.AreEqual(Key.DeadCharProcessed, escape.Key);

            window.RaiseEvent(escape);

            Assert.IsTrue(escape.Handled);
            Assert.IsFalse(kit.Keys.HasPendingChord, "Escape abandons the chord whether or not an accent is pending.");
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

    private static void WithRouter(Action<KeyTestKit, WorkbenchKeyRouter, Window> test, IEnumerable<WorkbenchKeyBinding>? extra = null, KeyDownHandlingOptions? options = null, IWorkbenchKeyGate? gate = null)
    {
        var kit = new KeyTestKit();

        kit.CreateAsync(extra: extra).GetAwaiter().GetResult();

        var window = CreateWindow();
        var router = new WorkbenchKeyRouter(kit.Keys, options, gate);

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

    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;

    // What the message loop of WPF does with every message before it raises an event of it. The message names no window, so WPF itself does nothing with it.
    private static void AnnounceMessage(int message)
    {
        var announced = new MSG { message = message };

        _ = ComponentDispatcher.RaiseThreadMessage(ref announced);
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

    // Binds Ctrl+Alt+E, a chord of a letter key, to a command that has no default key.
    private static void BindCtrlAltE(KeyTestKit kit)
    {
        var chord = new KeyChord(new KeyStroke(KeyCode.E, KeyModifiers.Control | KeyModifiers.Alt));

        Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(kit.Keys.Service.ApplyAsync("tab.back", [chord], KeyBindingConflictPolicy.Reject)));
    }

    private static KeyEventArgs Synthetic(Window window, Key key, ModifierKeys modifiers = ModifierKeys.None, bool isRepeat = false, bool altGr = false)
        => SyntheticKeyEvents.KeyDown(PresentationSource.FromVisual(window) ?? throw new InvalidOperationException("The window has no presentation source."), key, modifiers, isRepeat, altGr);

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

    // A gate that answers what the test says and keeps the keys it saw.
    private sealed class TestGate(Func<KeyEventArgs, KeyGateDecision> decide) : IWorkbenchKeyGate
    {
        public List<Key> Seen { get; } = [];

        public KeyGateDecision Check(KeyEventArgs e)
        {
            Seen.Add(e.Key);

            return decide(e);
        }
    }
}
