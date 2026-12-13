using Moq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Layout;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Services;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The key router of the editor over the key bindings of the editor: the options that keep the repeat and the AltGr of the old key filter, the rules of the gate as they reach a key press, and the keys
/// that the old filter ran under an accent (DECISIONS H.21 and H.24).
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorKeyRouterTests
{
    // The layouts of the accent tests: the identifier of the Windows layout, and the layout whose defaults the editor declares for it.
    private const string French = "0000040C";
    private const string German = "00000407";
    private const string UsInternational = "00020409";

    [TestMethod]
    public void TheKeyDownOptionsKeepTheRepeatAndTheAltGrOfTheOldFilter()
    {
        KeyDownHandlingOptions options = TombEditorKeys.CreateKeyDownOptions();

        Assert.IsFalse(options.IgnoreAutoRepeat);
        Assert.IsFalse(options.IgnoreAltGr);
    }

    [TestMethod]
    public void AHeldKeyRunsItsCommandOnEveryRepeat_AsItDidWithTheOldFilter()
    {
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.D1));
            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.D1, isRepeat: true));
            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.D1, isRepeat: true));

            Assert.AreEqual(3, rig.RunsOf("HighlightSplit1"), "Holding the key raised the split continuously.");
        });
    }

    [TestMethod]
    public void AnAltGrPressRunsACtrlAltCommand_AsItDidWithTheOldFilter()
    {
        WithRouterOnUiThread(KeyboardLayout.Qwertz, (rig, window, source) =>
        {
            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, Key.E, altGr: true);

            window.RaiseEvent(e);

            Assert.AreEqual(1, rig.RunsOf("SharpRandomFloorUp"), "AltGr+E is Ctrl+Alt+E on a German keyboard.");
            Assert.IsTrue(e.Handled);
        });
    }

    [TestMethod]
    public void WithTheOptionsOfTheToolkitTheRepeatAndAltGrWouldBeLost_WhichIsWhyTheEditorPassesItsOwn()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();
            var router = new WorkbenchKeyRouter(rig.Keys);

            try
            {
                router.Attach(window);

                PresentationSource source = OffscreenWindow.GetSource(window);

                window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.D1));
                window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.D1, isRepeat: true));
                window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.E, altGr: true));

                Assert.AreEqual(1, rig.RunsOf("HighlightSplit1"));
                Assert.AreEqual(0, rig.RunsOf("SharpRandomFloorUp"));
            }
            finally
            {
                router.Dispose();
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheGateReachesTheKeyPress_FlyModeTheTextRuleTheTimelineAndAlt()
    {
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            // The text rule, per key: a plain key and Ctrl+Z belong to a text box, Alt+T and Ctrl+N do not.
            rig.FocusedElement = new TextBox();

            KeyEventArgs plain = SyntheticKeyEvents.KeyDown(source, Key.D1);
            KeyEventArgs undo = SyntheticKeyEvents.KeyDown(source, Key.Z, ModifierKeys.Control);
            KeyEventArgs panel = SyntheticKeyEvents.KeyDown(source, Key.T, ModifierKeys.Alt);
            KeyEventArgs newLevel = SyntheticKeyEvents.KeyDown(source, Key.N, ModifierKeys.Control | ModifierKeys.Shift);

            foreach (KeyEventArgs e in new[] { plain, undo, panel, newLevel })
                window.RaiseEvent(e);

            Assert.IsFalse(plain.Handled);
            Assert.IsFalse(undo.Handled);
            Assert.AreEqual(0, rig.RunsOf("HighlightSplit1") + rig.RunsOf("Undo"), "A text box keeps its keys.");
            Assert.IsTrue(panel.Handled);
            Assert.AreEqual(1, rig.RunsOf("ShowTexturePanel"), "Alt+T is no text key.");
            Assert.IsTrue(newLevel.Handled);
            Assert.AreEqual(1, rig.RunsOf("NewLevel"));

            // Alt is consumed although no command is bound to the key, so the menu bar does not open.
            rig.FocusedElement = null;

            KeyEventArgs alt = SyntheticKeyEvents.KeyDown(source, Key.LeftAlt, ModifierKeys.Alt);
            KeyEventArgs altQ = SyntheticKeyEvents.KeyDown(source, Key.Q, ModifierKeys.Alt);

            window.RaiseEvent(alt);
            window.RaiseEvent(altQ);

            Assert.IsTrue(alt.Handled);
            Assert.IsTrue(altQ.Handled);

            // The reserved camera keys are nobody's.
            KeyEventArgs left = SyntheticKeyEvents.KeyDown(source, Key.Left);

            window.RaiseEvent(left);

            Assert.IsFalse(left.Handled);
        });
    }

    [TestMethod]
    public void AGlobalCommandThatTheUserMovedToAPlainKeyStaysOutOfATextBox_AsTheOldPerKeyRuleWas()
    {
        // H.22: AddCamera is a Global command (its default key is Alt+C). On a plain C the old filter left the key to a text box, and so does the gate.
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("AddCamera", [new KeyChord(new KeyStroke(KeyCode.C, KeyModifiers.None))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

            rig.FocusedElement = new TextBox();

            KeyEventArgs inText = SyntheticKeyEvents.KeyDown(source, Key.C);

            window.RaiseEvent(inText);

            Assert.IsFalse(inText.Handled);
            Assert.AreEqual(0, rig.RunsOf("AddCamera"));

            rig.FocusedElement = new Button();

            KeyEventArgs outside = SyntheticKeyEvents.KeyDown(source, Key.C);

            window.RaiseEvent(outside);

            Assert.IsTrue(outside.Handled);
            Assert.AreEqual(1, rig.RunsOf("AddCamera"));
        });
    }

    [TestMethod]
    public void TheRouterIsAttachedToTheMainWindowAndToTheFloatingWindowsOfBothDockingManagers()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            var first = new DockBox("first");
            var second = new DockBox("second");
            Window window = OffscreenWindow.Create(new Grid { Children = { first.Manager, second.Manager } });
            WorkbenchKeyRouter router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(static () => null, rig.Keys, rig.Focus, static () => null));

            try
            {
                TombEditorKeys.Attach(router, window, first.Manager, second.Manager);

                Window? firstFloating = first.Float();
                Window? secondFloating = second.Float();

                Assert.IsNotNull(firstFloating, "The first docking manager has a floating window.");
                Assert.IsNotNull(secondFloating, "The second docking manager has a floating window.");

                foreach (Window target in new[] { window, firstFloating, secondFloating })
                {
                    KeyEventArgs e = SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(target), Key.D1);

                    target.RaiseEvent(e);

                    Assert.IsTrue(e.Handled);
                }

                Assert.AreEqual(3, rig.RunsOf("HighlightSplit1"), "The main window and both floating windows reach the key bindings.");
            }
            finally
            {
                first.Close();
                second.Close();
                router.Dispose();
                window.Close();
            }
        });
    }

    // The accent's own key carries its own key, so a binding on it dispatches (DECISIONS H.21, corrected). These are ordinary tests: they pass with the installed Toolkit.
    [DataTestMethod]
    [DataRow(French, KeyboardLayout.Azerty, Key.Oem6, ModifierKeys.None, "IncreaseStepHeight", DisplayName = "French ^")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.Oem5, ModifierKeys.None, "RotateTexture", DisplayName = "German ^")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.Oem6, ModifierKeys.None, "IncreaseStepHeight", DisplayName = "German acute")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Oem3, ModifierKeys.None, "RotateTexture", DisplayName = "US International grave")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Oem3, ModifierKeys.Shift, "MirrorTexture", DisplayName = "US International tilde")]
    public void TheAccentsOwnKeyDispatchesItsBinding(string layoutId, KeyboardLayout defaults, Key key, ModifierKeys modifiers, string command)
    {
        WithLayout(layoutId, () => WithRouter(defaults, (rig, window, source) =>
        {
            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, modifiers);

            window.RaiseEvent(e);

            Assert.AreEqual(1, rig.RunsOf(command), $"{key} under the layout {layoutId} runs {command}.");
            Assert.IsTrue(e.Handled);
        }));
    }

    // While an accent is pending WPF reports Key.DeadCharProcessed for every key. The old filter read the virtual key and ran these; the Toolkit reads the key through GetPressedKey in the
    // package that follows 83.9. Until it is installed each of these runs, finds that the key did not dispatch, and ends Inconclusive with that reason; afterwards it enforces the dispatch.
    [DataTestMethod]
    [DataRow(French, KeyboardLayout.Azerty, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Left, ModifierKeys.Control, "MoveObjectLeft", DisplayName = "an arrow key (Ctrl+Left) under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Delete, ModifierKeys.None, "Delete", DisplayName = "Delete under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Escape, ModifierKeys.None, "CancelAnyAction", DisplayName = "Escape under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.W, ModifierKeys.Control, "Undo", DisplayName = "a letter (Ctrl+Z on AZERTY) under a pending French accent")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending German accent")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.Z, ModifierKeys.Control, "Undo", DisplayName = "a letter (Ctrl+Z on QWERTZ) under a pending German accent")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending US International accent")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Escape, ModifierKeys.None, "CancelAnyAction", DisplayName = "Escape under a pending US International accent")]
    public void AKeyPressedWhileAnAccentIsPendingDispatchesItsBinding(string layoutId, KeyboardLayout defaults, Key key, ModifierKeys modifiers, string command)
    {
        WithLayout(layoutId, () => WithRouter(defaults, (rig, window, source) =>
        {
            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, modifiers, isDeadKey: true);

            Assert.AreEqual(Key.DeadCharProcessed, e.Key, "The event is shaped as WPF shapes a press under a pending accent.");

            window.RaiseEvent(e);

            AssertDispatchedOrAwaitToolkit(rig.RunsOf(command) == 1 && e.Handled, $"{key} with {modifiers} did not run {command}, and its event is {(e.Handled ? "handled" : "not handled")}");
        }));
    }

    [TestMethod]
    public void TheGateReadsTheKeyUnderAPendingAccent_EscapeLeavesThePreviewAndAltIsStillConsumed()
    {
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            int previewEnded = 0;
            bool preview = true;
            var mode = new Mock<IEditorMode>();

            mode.SetupGet(static editor => editor.CameraPreviewMode).Returns(() => preview ? CameraPreviewType.Static : CameraPreviewType.None);
            mode.Setup(static editor => editor.ToggleCameraPreview(false, null)).Callback(() =>
            {
                previewEnded++;
                preview = false;
            });

            var gate = new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, static () => null);

            Assert.AreEqual(KeyGateDecision.Handle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Escape, isDeadKey: true)));
            Assert.AreEqual(1, previewEnded, "Escape under a pending accent leaves the preview, as the virtual key of the message did.");

            Assert.AreEqual(KeyGateDecision.DispatchAndHandle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.C, ModifierKeys.Alt, isDeadKey: true)), "Alt is consumed under a pending accent too.");
        });
    }

    private static void AssertDispatchedOrAwaitToolkit(bool dispatched, string whatFailed)
    {
        if (dispatched)
            return;

        if (HasGetPressedKey())
            Assert.Fail($"The installed Toolkit has GetPressedKey and the key still does not dispatch under a pending accent: {whatFailed}.");

        Assert.Inconclusive($"Awaiting the Toolkit GetPressedKey (DECISIONS H.24): {whatFailed}. Installed: {GetToolkitVersion()}.");
    }

    private static bool HasGetPressedKey()
        => typeof(KeyEventArgsExtensions).GetMethod("GetPressedKey", BindingFlags.Public | BindingFlags.Static, [typeof(KeyEventArgs)]) is not null;

    private static string GetToolkitVersion()
        => typeof(KeyEventArgsExtensions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    // The router and the rig over a window that no screen shows. The body runs on the thread that the caller is on, which has a dispatcher.
    private static void WithRouter(KeyboardLayout defaults, Action<TombEditorKeyRig, Window, PresentationSource> body)
    {
        using var rig = TombEditorKeyRig.Create(defaults);
        Window window = OffscreenWindow.Create();
        var mode = new Mock<IEditorMode>();
        WorkbenchKeyRouter router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => rig.FocusedElement));

        try
        {
            router.Attach(window);
            body(rig, window, OffscreenWindow.GetSource(window));
        }
        finally
        {
            router.Dispose();
            window.Close();
        }
    }

    // The same on the shared thread of the view tests, which has the application.
    private static void WithRouterOnUiThread(KeyboardLayout defaults, Action<TombEditorKeyRig, Window, PresentationSource> body)
        => StaUiThread.Run(() => WithRouter(defaults, body));

    // Runs the body on a thread of its own with a keyboard layout active, and gives the layout back. The body creates its own windows, which need no application.
    private static void WithLayout(string layoutId, Action body)
    {
        ExceptionDispatchInfo? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                using var layout = new KeyboardLayoutScope(layoutId);

                body();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        })
        {
            Name = "Keyboard layout test " + layoutId
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        failure?.Throw();
    }

    // A docking manager with one anchorable that can be floated, for the test of the floating windows.
    private sealed class DockBox
    {
        private readonly LayoutAnchorable _item;

        public DockBox(string title)
        {
            _item = new LayoutAnchorable { Title = title, ContentId = title, Content = new TextBox() };
            Manager = new DockingManager { Layout = new LayoutRoot { RootPanel = new LayoutPanel(new LayoutAnchorablePane(_item)) } };
        }

        public DockingManager Manager { get; }

        public Window? Float()
        {
            _item.Float();

            UiPump.Flush();

            return Manager.FloatingWindows.OfType<Window>().FirstOrDefault();
        }

        public void Close()
            => Manager.DockAllFloatingWindows();
    }
}
