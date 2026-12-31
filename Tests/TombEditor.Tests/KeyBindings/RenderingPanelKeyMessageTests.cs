using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib.Input;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The character messages of a key that the 3D view handled: they are eaten, so the default procedure of the child window does not beep for Alt and a letter.
/// </summary>
[TestClass]
[DoNotParallelize]
public class RenderingPanelKeyMessageTests
{
    private const int VkC = 0x43;

    [TestMethod]
    public void TheCharacterMessagesOfAHandledKeyAreEaten_ButNotTheOnesOfAKeyThatWasLeftAlone()
    {
        WithPanel(panel =>
        {
            IntPtr window = panel.Handle;

            // The message loop that pumps the key-down makes the character message of its own (TranslateMessage), and the test sends one more, so a phase holds at least one.

            // A handled Alt+C: the system character message is eaten.
            panel.HandledKeys.Add(EditorKey.C);
            AssertCharacters(panel, () => PostedKeys.Post(window, PostedKeys.WmSysKeyDown, VkC), PostedKeys.WmSysChar, expectedEaten: true, "a handled system key");

            // The same for a plain character.
            AssertCharacters(panel, () => PostedKeys.Post(window, PostedKeys.WmKeyDown, VkC), PostedKeys.WmChar, expectedEaten: true, "a handled key");

            // After the release the next character message is nobody's to eat.
            panel.HandledKeys.Clear();
            PostedKeys.Post(window, PostedKeys.WmKeyUp, VkC);
            UiPump.WaitUntil(() => panel.KeysUp == 1, "the key-up");
            panel.Chars.Clear();
            PostedKeys.SendChar(window, PostedKeys.WmChar, 'c');

            Assert.IsFalse(panel.Chars.Single().Handled, "A character message after the key came up is not eaten.");

            // A command that pumps messages while it runs (a modal dialog) delivers the character message from inside the dispatch, and the key ends unhandled: it is eaten all the same.
            panel.SendCharacterWhileDispatching = true;
            panel.Chars.Clear();
            PostedKeys.Post(window, PostedKeys.WmKeyDown, VkC);
            UiPump.WaitUntil(() => panel.KeysDown == 3, "the key-down of the key that pumps");

            Assert.AreEqual(true, panel.DuringDispatchHandled, "The character message that arrives during the dispatch is eaten, although the key ends unhandled.");

            panel.SendCharacterWhileDispatching = false;

            // A key that the 3D view left alone keeps its character message.
            AssertCharacters(panel, () => PostedKeys.Post(window, PostedKeys.WmKeyDown, VkC), PostedKeys.WmChar, expectedEaten: false, "a key that was left alone");
        });
    }

    private static void AssertCharacters(ProbePanel panel, Action postKeyDown, int characterMessage, bool expectedEaten, string what)
    {
        int keysDown = panel.KeysDown;

        panel.Chars.Clear();
        postKeyDown();
        UiPump.WaitUntil(() => panel.KeysDown == keysDown + 1, "the key-down of " + what);
        UiPump.Flush();
        PostedKeys.SendChar(panel.Handle, characterMessage, 'c');

        Assert.IsTrue(panel.Chars.Count >= 1, what + ": a character message reached the window procedure.");
        Assert.IsTrue(panel.Chars.All(character => character.Handled == expectedEaten), $"{what}: every character message is {(expectedEaten ? "eaten" : "left to the default procedure")}: " + string.Join(", ", panel.Chars));
    }

    private static void WithPanel(Action<ProbePanel> body)
    {
        StaUiThread.Run(() =>
        {
            var panel = new ProbePanel();
            Window window = OffscreenWindow.Create(new Grid { Children = { panel } });

            try
            {
                UiPump.WaitUntil(() => panel.Handle != IntPtr.Zero, "the native window of the 3D view");
                body(panel);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // The 3D view over no device, which handles the keys that the test says and records what its window procedure did with each character message.
    private sealed class ProbePanel : RenderingPanel
    {
        public HashSet<EditorKey> HandledKeys { get; } = [];

        public List<(int Message, bool Handled)> Chars { get; } = [];

        public bool SendCharacterWhileDispatching { get; set; }

        public bool? DuringDispatchHandled { get; private set; }

        public int KeysDown { get; private set; }

        public int KeysUp { get; private set; }

        protected override void OnKeyUp(EditorKeyEventArgs e)
        {
            KeysUp++;
            base.OnKeyUp(e);
        }

        protected override void OnKeyDown(EditorKeyEventArgs e)
        {
            KeysDown++;

            if (SendCharacterWhileDispatching)
            {
                int before = Chars.Count;

                PostedKeys.SendChar(Handle, PostedKeys.WmChar, 'c');

                DuringDispatchHandled = Chars[before].Handled;
            }

            if (HandledKeys.Contains(e.KeyCode))
                e.Handled = true;

            base.OnKeyDown(e);
        }

        protected override IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            IntPtr result = base.WndProc(hwnd, message, wParam, lParam, ref handled);

            if (message is 0x0102 or 0x0103 or 0x0106 or 0x0107)
                Chars.Add((message, handled));

            return result;
        }
    }
}
