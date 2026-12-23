using AvalonDock;
using AvalonDock.Layout;
using DarkUI.WPF.CustomControls;
using Moq;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Services;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The key router of the editor over the key bindings of the editor: the options that keep the repeat and the AltGr, the rules of the gate as they reach a key press, and the keys
/// that run under an accent.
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
            Assert.IsFalse(newLevel.Handled, "Ctrl+Shift+N has no Alt, so the key goes on after its command ran.");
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
    public void ShiftUpAndDown_ExtendTheRowsOfAList_AndRotateObjectsEverywhereElse()
    {
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            void Press(IInputElement? focused)
            {
                rig.FocusedElement = focused;

                foreach (Key key in new[] { Key.Up, Key.Down })
                {
                    KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, ModifierKeys.Shift);

                    window.RaiseEvent(e);
                    Assert.IsFalse(e.Handled, "The key goes on to the control.");
                }
            }

            int Rotations() => rig.RunsOf("RotateObjectUp") + rig.RunsOf("RotateObjectDown");

            var row = new ListBoxItem();
            var list = new ListBox { SelectionMode = SelectionMode.Extended };

            _ = list.Items.Add(row);

            Press(list);
            Press(row);
            Assert.AreEqual(0, Rotations(), "The keys select rows.");

            Press(null);
            Assert.AreEqual(2, Rotations(), "The 3D view.");

            list.SelectionMode = SelectionMode.Single;
            Press(row);
            Assert.AreEqual(4, Rotations(), "A list with one selected row.");
        });
    }

    [TestMethod]
    public void AGlobalCommandThatTheUserMovedToAPlainKeyStaysOutOfATextBox_AsTheOldPerKeyRuleWas()
    {
        // AddCamera is a Global command (its default key is Alt+C). On a plain C the key is left to a text box, as the legacy filter did.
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

            Assert.IsFalse(outside.Handled, "A key without Alt that ran its command goes on to the control.");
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
                TombEditorKeys.Attach(router, window, [], first.Manager, second.Manager);

                Window? firstFloating = first.Float();
                Window? secondFloating = second.Float();

                Assert.IsNotNull(firstFloating, "The first docking manager has a floating window.");
                Assert.IsNotNull(secondFloating, "The second docking manager has a floating window.");

                foreach (Window target in new[] { window, firstFloating, secondFloating })
                {
                    KeyEventArgs e = SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(target), Key.D1);

                    target.RaiseEvent(e);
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

    [TestMethod]
    public void AKeyWithTheFocusInsideAFloatingToolboxReachesTheRouterOnlyThroughItsOwnScope()
    {
        // The toolboxes are popups with no parent: a routed key event stops at the root of the popup, so the window never sees a key pressed in one.
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            var viewport = new Border();
            var button = new Button();
            Window window = OffscreenWindow.Create(viewport);
            var toolbox = new FloatingToolbox(viewport, new StackPanel { Children = { button } });
            var mode = new Mock<IEditorMode>();
            WorkbenchKeyRouter router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => rig.FocusedElement));

            try
            {
                router.Attach(window);

                button.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.D1));

                Assert.AreEqual(0, rig.RunsOf("HighlightSplit1"), "Attached to the window alone, the router does not see a key from inside the popup.");

                TombEditorKeys.Attach(router, window, [(FrameworkElement)toolbox.Child]);

                button.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.D1));

                Assert.AreEqual(1, rig.RunsOf("HighlightSplit1"), "Attached to the root of the toolbox, it does.");
                Assert.AreEqual(0, rig.RunsOf("HighlightSplit2"));

                router.Dispose();
                button.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.D1));

                Assert.AreEqual(1, rig.RunsOf("HighlightSplit1"), "Disposing the router detaches the toolbox.");
            }
            finally
            {
                router.Dispose();
                toolbox.Dispose();
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AnEditorDefaultCommandThatTheUserMovedToANonTextKeyRunsInATextBox_AsTheOldFilterRanIt()
    {
        // Delete is bound to a plain key by default; on Alt+F9 the legacy filter ran it with a text box focused, because a key with Alt is no text key.
        WithRouterOnUiThread(KeyboardLayout.Qwerty, (rig, window, source) =>
        {
            Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("Delete", [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.Alt))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

            rig.FocusedElement = new TextBox();

            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.F9, ModifierKeys.Alt));

            Assert.AreEqual(1, rig.RunsOf("Delete"));

            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.Delete));

            Assert.AreEqual(1, rig.RunsOf("Delete"), "The old plain key is no key of the command, and a plain key is a text key anyway.");

            // The pass-on path: a key with no Alt that is no text key (Ctrl+Delete) runs the command in a text box and goes on to the control.
            Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("Delete", [new KeyChord(new KeyStroke(KeyCode.Delete, KeyModifiers.Control))], KeyBindingConflictPolicy.Replace).GetAwaiter().GetResult());

            KeyEventArgs ctrlDelete = SyntheticKeyEvents.KeyDown(source, Key.Delete, ModifierKeys.Control);

            window.RaiseEvent(ctrlDelete);

            Assert.AreEqual(2, rig.RunsOf("Delete"), "Delete runs on Ctrl+Delete in a text box.");
            Assert.IsFalse(ctrlDelete.Handled, "The key goes on to the text box, as the legacy filter let it.");

            // A command with no default key, moved to Alt+F11: no text key either.
            Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("AddItem", [new KeyChord(new KeyStroke(KeyCode.F11, KeyModifiers.Alt))], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

            window.RaiseEvent(SyntheticKeyEvents.KeyDown(source, Key.F11, ModifierKeys.Alt));

            Assert.AreEqual(1, rig.RunsOf("AddItem"));
        });
    }

    [TestMethod]
    public void AKeyThatRanItsCommandReachesTheControlThatHandlesIt_AsItDidWithTheOldFilter()
    {
        // Escape cancels the action and still reaches a control that handles Escape (the asset grid clears its selection, the 2D map ends a rubber band), and Delete runs the Delete
        // command and the delete of a list that handles Delete (the trigger list).
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            var control = new Button();
            var seen = new List<Key>();
            Window window = OffscreenWindow.Create(control);
            var mode = new Mock<IEditorMode>();
            WorkbenchKeyRouter router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => rig.FocusedElement));

            try
            {
                router.Attach(window);
                control.PreviewKeyDown += (_, e) => seen.Add(e.Key);
                rig.FocusedElement = control;

                control.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.Escape));
                control.RaiseEvent(SyntheticKeyEvents.KeyDown(OffscreenWindow.GetSource(window), Key.Delete));

                Assert.AreEqual(1, rig.RunsOf("CancelAnyAction"));
                Assert.AreEqual(1, rig.RunsOf("Delete"));
                CollectionAssert.AreEqual(new[] { Key.Escape, Key.Delete }, seen, "Both keys reach the control after their commands ran.");
            }
            finally
            {
                router.Dispose();
                window.Close();
            }
        });
    }

    // The accent's own key carries its own key, so a binding on it dispatches.
    [DataTestMethod]
    [DataRow(French, KeyboardLayout.Azerty, Key.Oem6, ModifierKeys.None, "IncreaseStepHeight", DisplayName = "French ^")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.Oem5, ModifierKeys.None, "RotateTexture", DisplayName = "German ^")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.Oem6, ModifierKeys.None, "IncreaseStepHeight", DisplayName = "German acute")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Oem3, ModifierKeys.None, "RotateTexture", DisplayName = "US International grave")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Oem3, ModifierKeys.Shift, "MirrorTexture", DisplayName = "US International tilde")]
    public void TheAccentsOwnKeyDispatchesItsBinding(string layoutId, KeyboardLayout defaults, Key key, ModifierKeys modifiers, string command)
    {
        KeyboardLayoutScope.Run(layoutId, () => WithRouter(defaults, (rig, window, source) =>
        {
            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, modifiers);

            window.RaiseEvent(e);

            Assert.AreEqual(1, rig.RunsOf(command), $"{key} under the layout {layoutId} runs {command}.");
        }));
    }

    // While an accent is pending WPF reports Key.DeadCharProcessed for every key. The Toolkit reads the key behind the mark
    // (KeyEventArgsExtensions.GetPressedKey, and the key press of the dispatcher), so each of these dispatches.
    [DataTestMethod]
    [DataRow(French, KeyboardLayout.Azerty, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Left, ModifierKeys.Control, "MoveObjectLeft", DisplayName = "an arrow key (Ctrl+Left) under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Delete, ModifierKeys.None, "Delete", DisplayName = "Delete under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.Escape, ModifierKeys.None, "CancelAnyAction", DisplayName = "Escape under a pending French accent")]
    [DataRow(French, KeyboardLayout.Azerty, Key.W, ModifierKeys.Control, "Undo", DisplayName = "a letter (Ctrl+Z on AZERTY) under a pending French accent")]
    [DataRow(German, KeyboardLayout.Qwertz, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending German accent")]
    // The defaults of the QWERTZ layout put Undo on the character key that the QWERTY table calls Y (the old table swaps Y and Z), which is the key labeled Y on a German keyboard.
    [DataRow(German, KeyboardLayout.Qwertz, Key.Y, ModifierKeys.Control, "Undo", DisplayName = "a letter (Ctrl+Y, the Undo key of QWERTZ) under a pending German accent")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.F1, ModifierKeys.None, "Switch2DMode", DisplayName = "an F-key under a pending US International accent")]
    [DataRow(UsInternational, KeyboardLayout.Qwerty, Key.Escape, ModifierKeys.None, "CancelAnyAction", DisplayName = "Escape under a pending US International accent")]
    public void AKeyPressedWhileAnAccentIsPendingDispatchesItsBinding(string layoutId, KeyboardLayout defaults, Key key, ModifierKeys modifiers, string command)
    {
        KeyboardLayoutScope.Run(layoutId, () => WithRouter(defaults, (rig, window, source) =>
        {
            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, modifiers, isDeadKey: true);

            Assert.AreEqual(Key.DeadCharProcessed, e.Key, "The event is shaped as WPF shapes a press under a pending accent.");

            window.RaiseEvent(e);

            Assert.AreEqual(1, rig.RunsOf(command), $"{key} with {modifiers} under a pending accent did not run {command}.");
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
