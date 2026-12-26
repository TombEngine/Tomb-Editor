using Moq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Services;
using TombLib.Input;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The keys of the editor end to end: key messages are posted to the native window of the 3D view, and the commands that the key bindings bind to them run through the router, the gate and the key
/// bindings of the editor. No real key is pressed: the messages go to a window that no screen shows and that is never activated.
/// </summary>
/// <remarks>
/// A key message posted to a WPF window that is not active is dropped by WPF, and a window must not be activated by a test (that would take the focus of the user), so the path of a key through a
/// WPF control of the main window cannot be driven this way: the router and the gate are tested with key events that the tests make (<c>TombEditorKeyRouterTests</c>, <c>TombEditorKeyGateTests</c>), and
/// the manual check list of the switch covers the real window. An attempt to post to the window made the shared UI thread of the tests spin after other tests had changed the keyboard layouts, so it is not kept.
/// </remarks>
[TestClass]
[DoNotParallelize]
public class TombEditorPostedKeyTests
{
    private const int VkF1 = 0x70;
    private const int VkD1 = 0x31;
    private const int VkE = 0x45;
    private const int VkZ = 0x5A;

    [TestMethod]
    public void AKeyPostedToThe3DViewRunsItsCommand_AndEveryRepeatRunsItAgain()
    {
        WithPanel((rig, _, panel) =>
        {
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkD1);
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkD1, isRepeat: true);
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkD1, isRepeat: true);

            UiPump.WaitUntil(() => rig.RunsOf("HighlightSplit1") == 3, "three presses of the key to reach the command");

            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyUp, VkD1);
            UiPump.WaitUntil(() => panel.KeysReleased.Count == 1, "the release of the key to reach the 3D view");

            Assert.AreEqual(EditorKey.D1, panel.KeysReleased.Single(), "The key-up goes to the 3D view, which ends the highlight of a split with it.");
            Assert.AreEqual(3, rig.RunsOf("HighlightSplit1"));
        });
    }

    [TestMethod]
    public void TheModifiersOfAKeyPostedToThe3DViewAreTheOnesHeld()
    {
        WithPanel((rig, keys, panel) =>
        {
            keys.Hold(control: true);
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkZ);
            UiPump.WaitUntil(() => rig.RunsOf("Undo") == 1, "Ctrl+Z to run Undo");

            keys.Hold();
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkZ);
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, VkF1);

            // The messages are handled in order, so the plain Z has been seen when the F-key has run.
            UiPump.WaitUntil(() => rig.RunsOf("Switch2DMode") == 1, "the F-key after the plain Z to run");

            Assert.AreEqual(1, rig.RunsOf("Undo"), "A plain Z is not Undo: the modifiers that the 3D view reports are the ones that are held.");
        });
    }

    [TestMethod]
    public void AnAltGrPressPostedToThe3DViewRunsACtrlAltCommand()
    {
        WithPanel((rig, keys, panel) =>
        {
            keys.Hold(altGr: true);
            PostedKeys.Post(panel.Handle, PostedKeys.WmSysKeyDown, VkE);

            UiPump.WaitUntil(() => rig.RunsOf("SharpRandomFloorUp") == 1, "AltGr+E to run the command of Ctrl+Alt+E");
        });
    }

    [TestMethod]
    public void AKeyThatWpfRoutedToThe3DViewBeforeItsMessageArrives_RunsItsCommandOnce()
    {
        WithPanel((rig, _, panel) =>
        {
            var message = new MSG { hwnd = panel.Handle, message = PostedKeys.WmKeyDown, wParam = VkF1, lParam = 1 };

            PostedKeys.RouteAsWpf(panel, message, Key.F1);
            Assert.AreEqual(1, rig.RunsOf("Switch2DMode"), "The router sees the key that WPF routes.");

            PostedKeys.Send(panel.Handle, message);
            Assert.AreEqual(1, rig.RunsOf("Switch2DMode"), "The message of the same key press runs nothing again.");
            Assert.AreEqual(1, panel.KeysPressed.Count, "The 3D view still gets the key.");

            // A message that WPF did not route (the window is not active) is the only one of its key press.
            PostedKeys.Send(panel.Handle, message);
            Assert.AreEqual(2, rig.RunsOf("Switch2DMode"));

            // A held key: both ways again for every repeat.
            for (int repeat = 0; repeat < 3; repeat++)
            {
                PostedKeys.RouteAsWpf(panel, message, Key.F1);
                PostedKeys.Send(panel.Handle, message);
            }

            Assert.AreEqual(5, rig.RunsOf("Switch2DMode"));
        });
    }

    private const string French = "0000040C";
    private const string German = "00000407";

    // The keys of the accents, posted to the 3D view under the real layouts: the 3D view gets the virtual key of the accent's own key, which is a key of its own.
    [DataTestMethod]
    [DataRow(French, KeyboardLayout.Azerty, 0xDD, "IncreaseStepHeight", DisplayName = "French ^")]
    [DataRow(German, KeyboardLayout.Qwertz, 0xDC, "RotateTexture", DisplayName = "German ^")]
    [DataRow(German, KeyboardLayout.Qwertz, 0xDD, "IncreaseStepHeight", DisplayName = "German acute")]
    public void TheAccentKeyPostedToThe3DViewRunsItsCommandUnderTheLayout(string layoutId, KeyboardLayout defaults, int virtualKey, string command)
    {
        KeyboardLayoutScope.Run(layoutId, () => WithPanelHere(defaults, (rig, keys, panel) =>
        {
            PostedKeys.Post(panel.Handle, PostedKeys.WmKeyDown, virtualKey);

            UiPump.WaitUntil(() => rig.RunsOf(command) == 1, $"the accent key to run {command}");
        }));
    }

    private static void WithPanel(Action<TombEditorKeyRig, PostedKeys, RecordingPanel> body)
        => StaUiThread.Run(() => WithPanelHere(KeyboardLayout.Qwerty, body));

    // The window, the 3D view and the router on the thread that the caller is on, which has a dispatcher.
    private static void WithPanelHere(KeyboardLayout defaults, Action<TombEditorKeyRig, PostedKeys, RecordingPanel> body)
    {
        using var rig = TombEditorKeyRig.Create(defaults);
        using var keys = new PostedKeys();
        var panel = new RecordingPanel();
        Window window = OffscreenWindow.Create(new Grid { Children = { panel } });
        var mode = new Mock<IEditorMode>();
        var router = TombEditorKeys.CreateRouter(rig.Keys, new TombEditorKeyGate(() => mode.Object, rig.Keys, rig.Focus, () => rig.FocusedElement));

        try
        {
            router.Attach(window);
            UiPump.WaitUntil(() => panel.Handle != IntPtr.Zero, "the native window of the 3D view");
            body(rig, keys, panel);
        }
        finally
        {
            router.Dispose();
            window.Close();
        }
    }

    // The 3D view of the editor over no device: the native window and its key messages are the real ones.
    private sealed class RecordingPanel : RenderingPanel
    {
        public List<EditorKey> KeysPressed { get; } = [];

        public List<EditorKey> KeysReleased { get; } = [];

        protected override void OnKeyDown(EditorKeyEventArgs e)
        {
            KeysPressed.Add(e.KeyData & EditorKey.KeyCode);
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(EditorKeyEventArgs e)
        {
            KeysReleased.Add(e.KeyData & EditorKey.KeyCode);
            base.OnKeyUp(e);
        }
    }
}
