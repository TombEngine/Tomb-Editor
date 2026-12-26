using Keys = TombLib.Input.EditorKey;
using Moq;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.FlybyTimeline.UI;
using TombEditor.Services;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The gate of the key router against the legacy key filter of the main window: every rule of the filter, for every key of a table, in every mode and with every kind of focus. The legacy filter is copied into
/// <see cref="LegacyKeyFilterOracle"/>, so the gate is checked against what the filter did. A combo box without a text field is the exception: the filter kept keys from it that it has no use for.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorKeyGateTests
{
    /// <summary>One key: what the legacy filter read from the message, and the WPF event that makes the same press.</summary>
    private sealed record Press(string Name, Keys KeyData, Key Key, ModifierKeys Modifiers);

    private static readonly Press[] s_presses =
    [
        new("F8 (PreviewCamera)", Keys.F8, Key.F8, ModifierKeys.None),
        new("Shift+Z (ToggleFlyMode)", Keys.Shift | Keys.Z, Key.Z, ModifierKeys.Shift),
        new("Escape", Keys.Escape, Key.Escape, ModifierKeys.None),
        new("Left", Keys.Left, Key.Left, ModifierKeys.None),
        new("Right", Keys.Right, Key.Right, ModifierKeys.None),
        new("Up", Keys.Up, Key.Up, ModifierKeys.None),
        new("Down", Keys.Down, Key.Down, ModifierKeys.None),
        new("PageUp", Keys.PageUp, Key.PageUp, ModifierKeys.None),
        new("PageDown", Keys.PageDown, Key.PageDown, ModifierKeys.None),
        new("Ctrl+Left", Keys.Control | Keys.Left, Key.Left, ModifierKeys.Control),
        new("Shift+Left", Keys.Shift | Keys.Left, Key.Left, ModifierKeys.Shift),
        new("Q", Keys.Q, Key.Q, ModifierKeys.None),
        new("1", Keys.D1, Key.D1, ModifierKeys.None),
        new("Shift+Q", Keys.Shift | Keys.Q, Key.Q, ModifierKeys.Shift),
        new("Ctrl+Z", Keys.Control | Keys.Z, Key.Z, ModifierKeys.Control),
        new("Ctrl+S", Keys.Control | Keys.S, Key.S, ModifierKeys.Control),
        new("Ctrl+Shift+S", Keys.Control | Keys.Shift | Keys.S, Key.S, ModifierKeys.Control | ModifierKeys.Shift),
        new("Ctrl+N", Keys.Control | Keys.N, Key.N, ModifierKeys.Control),
        new("Ctrl+F", Keys.Control | Keys.F, Key.F, ModifierKeys.Control),
        new("Ctrl+A", Keys.Control | Keys.A, Key.A, ModifierKeys.Control),
        new("Ctrl+C", Keys.Control | Keys.C, Key.C, ModifierKeys.Control),
        new("Ctrl+V", Keys.Control | Keys.V, Key.V, ModifierKeys.Control),
        new("Ctrl+X", Keys.Control | Keys.X, Key.X, ModifierKeys.Control),
        new("Alt+C", Keys.Alt | Keys.C, Key.C, ModifierKeys.Alt),
        new("Alt+T", Keys.Alt | Keys.T, Key.T, ModifierKeys.Alt),
        new("Alt+F4", Keys.Alt | Keys.F4, Key.F4, ModifierKeys.Alt),
        new("Ctrl+Alt+E", Keys.Control | Keys.Alt | Keys.E, Key.E, ModifierKeys.Control | ModifierKeys.Alt),
        new("Alt alone", Keys.Menu | Keys.Alt, Key.LeftAlt, ModifierKeys.Alt),
        new("Ctrl alone", Keys.ControlKey | Keys.Control, Key.LeftCtrl, ModifierKeys.Control),
        new("Shift alone", Keys.ShiftKey | Keys.Shift, Key.LeftShift, ModifierKeys.Shift),
        new("Delete", Keys.Delete, Key.Delete, ModifierKeys.None),
        new("Back", Keys.Back, Key.Back, ModifierKeys.None),
        new("Space", Keys.Space, Key.Space, ModifierKeys.None),
        new("Shift+Delete", Keys.Shift | Keys.Delete, Key.Delete, ModifierKeys.Shift),
        new("Ctrl+Delete", Keys.Control | Keys.Delete, Key.Delete, ModifierKeys.Control),
        new("Tab", Keys.Tab, Key.Tab, ModifierKeys.None),
        new("Enter", Keys.Return, Key.Return, ModifierKeys.None),
        new("F5", Keys.F5, Key.F5, ModifierKeys.None),
        new("Shift+F1", Keys.Shift | Keys.F1, Key.F1, ModifierKeys.Shift)
    ];

    // The focus: the controls that the legacy filter looked at (the text inputs, the timeline) and the ones that it did not (lists, grids, buttons, nothing).
    private static readonly (string Name, Func<IInputElement?> Create)[] s_focuses =
    [
        ("nothing", static () => null),
        ("TextBox", static () => new TextBox()),
        ("RichTextBox", static () => new RichTextBox()),
        ("PasswordBox", static () => new PasswordBox()),
        ("editable ComboBox", static () => new ComboBox { IsEditable = true }),
        ("ListBox", static () => new ListBox()),
        ("DataGrid", static () => new DataGrid()),
        ("Button", static () => new Button()),
        ("FlybyTimelineControl", static () => new FlybyTimelineControl())
    ];

    [TestMethod]
    public void TheGateDecidesAsTheOldFilterDid_ForEveryKeyOfTheTableInEveryModeAndFocus()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            var oldHotkeys = new HotkeySets(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);
                bool flyMode = false;
                bool previewMode = false;

                var mode = new Mock<IEditorMode>();

                mode.SetupGet(static editor => editor.FlyMode).Returns(() => flyMode);
                mode.SetupGet(static editor => editor.CameraPreviewMode).Returns(() => previewMode ? CameraPreviewType.Static : CameraPreviewType.None);

                IInputElement? focused = null;
                var gate = new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => focused);
                var seen = new HashSet<KeyGateDecision>();
                int compared = 0;

                foreach ((bool fly, bool preview) in new[] { (false, false), (true, false), (false, true), (true, true) })
                {
                    flyMode = fly;
                    previewMode = preview;

                    foreach ((string focusName, Func<IInputElement?> create) in s_focuses)
                    {
                        focused = create();
                        rig.FocusedElement = focused;

                        foreach (Press press in s_presses)
                        {
                            mode.Invocations.Clear();

                            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, press.Key, press.Modifiers);
                            KeyGateDecision decision = gate.Check(e);
                            LegacyKeyFilterOracle.Decision expected = LegacyKeyFilterOracle.Run(
                                press.KeyData,
                                fly,
                                preview,
                                oldHotkeys["ToggleFlyMode"].Contains((Hotkey)press.KeyData),
                                oldHotkeys["PreviewCamera"].Contains((Hotkey)press.KeyData) || oldHotkeys["ToggleFlyMode"].Contains((Hotkey)press.KeyData),
                                focused);
                            string context = $"{press.Name}, fly={fly}, preview={preview}, focus={focusName}";

                            Assert.AreEqual(expected.Swallowed, IsSwallowed(decision), context + ": swallowed");
                            Assert.AreEqual(expected.RanHotkeys, RunsCommands(decision), context + ": commands run");

                            mode.Verify(static editor => editor.ToggleCameraPreview(false, null), expected.LeftPreview ? Times.Once() : Times.Never(), context + ": the preview ends");

                            seen.Add(decision);
                            compared++;
                        }
                    }
                }

                Assert.AreEqual(4 * s_focuses.Length * s_presses.Length, compared);
                CollectionAssert.AreEquivalent(new[] { KeyGateDecision.DispatchAndPassOn, KeyGateDecision.DispatchAndHandle, KeyGateDecision.Ignore, KeyGateDecision.Handle }, seen.ToArray(), "The table reaches every decision that the gate gives, so the comparison is not empty. A plain Dispatch is never given: a key whose command ran goes on to the control.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AComboBoxWithoutATextField_KeepsTheKeysThatChooseAnEntry_AndLetsTheOthersRunTheirCommands()
        => StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);
                var list = new ComboBox();
                var gate = new TombEditorKeyGate(static () => null, rig.Keys, rig.Focus, () => list);

                rig.FocusedElement = list;

                foreach (Key key in new[] { Key.Z, Key.Y, Key.S })
                    Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, key, ModifierKeys.Control)), $"Ctrl+{key}");

                foreach (Key key in new[] { Key.Q, Key.Enter, Key.Space, Key.Down })
                    Assert.AreEqual(KeyGateDecision.Ignore, gate.Check(SyntheticKeyEvents.KeyDown(source, key)), key.ToString());

                Assert.AreEqual(KeyGateDecision.Ignore, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Q, ModifierKeys.Shift)), "A capital letter also looks for an entry.");
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void TheFlyModeLetsTheKeyOfToggleFlyModeThrough_WhateverTheUserBoundItTo()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);
                var mode = new Mock<IEditorMode>();

                mode.SetupGet(static editor => editor.FlyMode).Returns(true);

                var gate = new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => null);

                Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Z, ModifierKeys.Shift)), "The default key of ToggleFlyMode.");
                Assert.AreEqual(KeyGateDecision.Ignore, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.F9)), "Another key is dropped.");

                var f9 = new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.None));

                Assert.AreEqual(KeyBindingOutcome.Succeeded, rig.Keys.Service.ApplyAsync("ToggleFlyMode", [f9], KeyBindingConflictPolicy.Reject).GetAwaiter().GetResult());

                Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.F9)), "The key that the user chose is the key of the command now.");
                Assert.AreEqual(KeyGateDecision.Ignore, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Z, ModifierKeys.Shift)), "The old key is dropped.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheCameraPreviewLetsTheKeysOfPreviewCameraAndOfTheFlyModeThrough_AndEscapeLeavesIt()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);
                var mode = new Mock<IEditorMode>();

                mode.SetupGet(static editor => editor.CameraPreviewMode).Returns(CameraPreviewType.Static);

                var gate = new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => null);

                Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.F8)), "F8 is the key of PreviewCamera.");
                Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Z, ModifierKeys.Shift)), "Shift+Z is the key of ToggleFlyMode, which ends the preview and flies.");
                Assert.AreEqual(KeyGateDecision.Handle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Q)), "Every other key is consumed.");
                Assert.AreEqual(KeyGateDecision.Handle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Left)), "The arrow keys too: the preview has no camera to move.");

                mode.Verify(static editor => editor.ToggleCameraPreview(false, null), Times.Never());

                Assert.AreEqual(KeyGateDecision.Handle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Escape)));

                mode.Verify(static editor => editor.ToggleCameraPreview(false, null), Times.Once());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void WithNoEditorThereIsNoFlyModeAndNoPreview_ButTheOtherRulesApply()
    {
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);
                IInputElement? focused = null;
                var gate = new TombEditorKeyGate(static () => null, rig.Keys, rig.Focus, () => focused);

                Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Q)));

                focused = new TextBox();
                rig.FocusedElement = focused;

                Assert.AreEqual(KeyGateDecision.Ignore, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.Q)), "The text rule applies without an editor too.");
                Assert.AreEqual(KeyGateDecision.DispatchAndHandle, gate.Check(SyntheticKeyEvents.KeyDown(source, Key.C, ModifierKeys.Alt)));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheRouterConsumesTheKeysThatTheOldFilterSwallowed_AndOnlyThose()
    {
        // The oracle's "swallowed" is the legacy return value, which the host (the thread filter) turned into "the key goes no further". Through the router the same keys, with bound commands,
        // must end consumed (Handled) or not, key for key.
        StaUiThread.Run(() =>
        {
            using var rig = TombEditorKeyRig.Create(KeyboardLayout.Qwerty);
            var oldHotkeys = new HotkeySets(KeyboardLayout.Qwerty);
            Window window = OffscreenWindow.Create();
            bool flyMode = false;
            bool previewMode = false;
            var mode = new Mock<IEditorMode>();

            mode.SetupGet(static editor => editor.FlyMode).Returns(() => flyMode);
            mode.SetupGet(static editor => editor.CameraPreviewMode).Returns(() => previewMode ? CameraPreviewType.Static : CameraPreviewType.None);

            var router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => rig.FocusedElement));
            int bound = 0;
            int mustHaveRun = 0;

            try
            {
                router.Attach(window);

                PresentationSource source = OffscreenWindow.GetSource(window);

                foreach ((bool fly, bool preview) in new[] { (false, false), (true, false), (false, true), (true, true) })
                {
                    flyMode = fly;
                    previewMode = preview;

                    foreach ((string focusName, Func<IInputElement?> create) in s_focuses)
                    {
                        rig.FocusedElement = create();

                        foreach (Press press in s_presses)
                        {
                            int before = rig.Ran.Count;
                            KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, press.Key, press.Modifiers);

                            window.RaiseEvent(e);

                            LegacyKeyFilterOracle.Decision expected = LegacyKeyFilterOracle.Run(
                                press.KeyData,
                                fly,
                                preview,
                                oldHotkeys["ToggleFlyMode"].Contains((Hotkey)press.KeyData),
                                oldHotkeys["PreviewCamera"].Contains((Hotkey)press.KeyData) || oldHotkeys["ToggleFlyMode"].Contains((Hotkey)press.KeyData),
                                rig.FocusedElement);

                            Assert.AreEqual(expected.Swallowed, e.Handled, $"{press.Name}, fly={fly}, preview={preview}, focus={focusName}: consumed");
                            Assert.IsTrue(rig.Ran.Count == before || expected.RanHotkeys, $"{press.Name}, fly={fly}, preview={preview}, focus={focusName}: a command ran where the legacy filter did not run the hotkeys");

                            // The converse, for each case: a key that has a command, where the legacy filter ran the hotkeys, ran it.
                            if (expected.RanHotkeys && oldHotkeys.Any(set => set.Value.Contains((Hotkey)press.KeyData)))
                            {
                                Assert.IsTrue(rig.Ran.Count > before, $"{press.Name}, fly={fly}, preview={preview}, focus={focusName}: the legacy filter ran a command here and the router did not");
                                mustHaveRun++;
                            }

                            if (expected.RanHotkeys && rig.Ran.Count > before)
                                bound++;
                        }
                    }
                }

                Assert.IsTrue(bound > 100, "The table has plenty of keys with a bound command that ran: " + bound);
                Assert.AreEqual(bound, mustHaveRun, "Every key that ran a command is one that the legacy filter ran too, and the converse holds case by case.");
            }
            finally
            {
                router.Dispose();
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheKeyDataIsTheVirtualKeyAndTheHeldModifiers_AsTheOldFilterReadThem()
    {
        StaUiThread.Run(() =>
        {
            Window window = OffscreenWindow.Create();

            try
            {
                PresentationSource source = OffscreenWindow.GetSource(window);

                foreach (Press press in s_presses)
                    Assert.AreEqual(press.KeyData, EditorKeyData.From(SyntheticKeyEvents.KeyDown(source, press.Key, press.Modifiers)), press.Name);

                Assert.AreEqual(Keys.Oem6, EditorKeyData.From(SyntheticKeyEvents.KeyDown(source, Key.Oem6, isDeadKey: true)), "A dead key has the virtual key that the legacy filter read from the message.");
                Assert.AreEqual(Keys.Oem3 | Keys.Shift, EditorKeyData.From(SyntheticKeyEvents.KeyDown(source, Key.Oem3, ModifierKeys.Shift, isDeadKey: true)));
                Assert.AreEqual(Keys.Control | Keys.Alt | Keys.E, EditorKeyData.From(SyntheticKeyEvents.KeyDown(source, Key.E, altGr: true)), "AltGr is Ctrl+Alt, as it was.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static bool IsSwallowed(KeyGateDecision decision)
        => decision is KeyGateDecision.DispatchAndHandle or KeyGateDecision.Handle;

    private static bool RunsCommands(KeyGateDecision decision)
        => decision is KeyGateDecision.Dispatch or KeyGateDecision.DispatchAndPassOn or KeyGateDecision.DispatchAndHandle;
}
