using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.Wpf;
using System.Globalization;
using System.Windows.Input;
using TombEditor.Commands;
using TombLib.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The map from the keys of the legacy hotkeys (virtual key codes) to the keys of the key bindings.
/// </summary>
[TestClass]
public class EditorKeyMapTests
{
    // The keys that the map must give, written from the codes of the Windows API and the names of the key bindings, not from the names of the enumeration that the map is made of.
    private static readonly (int Code, KeyCode Key)[] s_specials =
    [
        (0x03, KeyCode.Cancel), (0x08, KeyCode.Backspace), (0x09, KeyCode.Tab), (0x0C, KeyCode.Clear), (0x0D, KeyCode.Enter), (0x13, KeyCode.Pause), (0x1B, KeyCode.Escape),
        (0x20, KeyCode.Space), (0x21, KeyCode.PageUp), (0x22, KeyCode.PageDown), (0x23, KeyCode.End), (0x24, KeyCode.Home), (0x25, KeyCode.Left), (0x26, KeyCode.Up),
        (0x27, KeyCode.Right), (0x28, KeyCode.Down), (0x2C, KeyCode.PrintScreen), (0x2D, KeyCode.Insert), (0x2E, KeyCode.Delete), (0x6A, KeyCode.Multiply), (0x6B, KeyCode.Add),
        (0x6D, KeyCode.Subtract), (0x6E, KeyCode.Decimal), (0x6F, KeyCode.Divide),
        (0xBA, KeyCode.Semicolon), (0xBB, KeyCode.Equals), (0xBC, KeyCode.Comma), (0xBD, KeyCode.Minus), (0xBE, KeyCode.Period), (0xBF, KeyCode.Slash), (0xC0, KeyCode.Grave),
        (0xDB, KeyCode.LeftBracket), (0xDC, KeyCode.Backslash), (0xDD, KeyCode.RightBracket), (0xDE, KeyCode.Apostrophe), (0xDF, KeyCode.Oem8), (0xE2, KeyCode.IntlBackslash)
    ];

    [TestMethod]
    public void TheSpecialKeysOfTheWindowsApiMapToTheKeysOfTheKeyBindings()
    {
        foreach ((int code, KeyCode expected) in s_specials)
        {
            Assert.IsTrue(EditorKeyMap.TryGetKeyCode((EditorKey)code, out KeyCode actual), "0x" + code.ToString("X2", CultureInfo.InvariantCulture));
            Assert.AreEqual(expected, actual, "0x" + code.ToString("X2", CultureInfo.InvariantCulture));
        }
    }

    [TestMethod]
    public void TheDigitsTheLettersTheKeypadAndTheFunctionKeysMapByTheirCodes()
    {
        for (int digit = 0; digit <= 9; digit++)
        {
            Assert.IsTrue(EditorKeyMap.TryGetKeyCode((EditorKey)(0x30 + digit), out KeyCode row));
            Assert.AreEqual(Enum.Parse<KeyCode>("D" + digit), row);
            Assert.IsTrue(EditorKeyMap.TryGetKeyCode((EditorKey)(0x60 + digit), out KeyCode pad));
            Assert.AreEqual(Enum.Parse<KeyCode>("NumPad" + digit), pad);
        }

        for (int letter = 0; letter < 26; letter++)
        {
            Assert.IsTrue(EditorKeyMap.TryGetKeyCode((EditorKey)(0x41 + letter), out KeyCode key));
            Assert.AreEqual(Enum.Parse<KeyCode>(((char)('A' + letter)).ToString()), key);
        }

        for (int number = 1; number <= 24; number++)
        {
            Assert.IsTrue(EditorKeyMap.TryGetKeyCode((EditorKey)(0x6F + number), out KeyCode key));
            Assert.AreEqual(Enum.Parse<KeyCode>("F" + number), key);
        }
    }

    [TestMethod]
    public void EveryMappedKeyIsTheKeyThatTheRouterOfTheKeyBindingsMakesOfThatVirtualKey()
    {
        // The router turns the WPF key of a press into a key code with the table of the Toolkit. A key that the editor maps differently would be a key that never dispatches.
        foreach (EditorKey key in EditorKeyMap.MappedKeys)
        {
            Key wpfKey = KeyInterop.KeyFromVirtualKey((int)key);

            Assert.IsTrue(EditorKeyMap.TryGetKeyCode(key, out KeyCode mapped));
            Assert.AreEqual(mapped, KeyCodeConversion.ToKeyCode(wpfKey), $"{key} ({(int)key}) is the WPF key {wpfKey}.");
        }
    }

    [DataTestMethod]
    [DataRow(EditorKey.Capital)]
    [DataRow(EditorKey.Scroll)]
    [DataRow(EditorKey.NumLock)]
    [DataRow(EditorKey.LWin)]
    [DataRow(EditorKey.RWin)]
    [DataRow(EditorKey.LButton)]
    [DataRow(EditorKey.ShiftKey)]
    [DataRow(EditorKey.ControlKey)]
    [DataRow(EditorKey.Menu)]
    [DataRow(EditorKey.None)]
    public void TheKeysThatTheKeyBindingsCannotHoldHaveNoKey(EditorKey key)
        => Assert.IsFalse(EditorKeyMap.TryGetKeyCode(key, out _));

    [TestMethod]
    public void NoTwoKeysMapToOneKey_AndTheModifiersOfAKeyAreIgnoredByTheLookup()
    {
        KeyCode[] codes = [.. EditorKeyMap.MappedKeys.Select(key => EditorKeyMap.TryGetKeyCode(key, out KeyCode code) ? code : throw new AssertFailedException(key.ToString()))];

        Assert.AreEqual(codes.Length, codes.Distinct().Count(), "Two legacy keys that name one key would be a chord that two commands share without the user knowing.");
        Assert.IsTrue(EditorKeyMap.TryGetKeyCode(EditorKey.Control | EditorKey.Shift | EditorKey.S, out KeyCode s));
        Assert.AreEqual(KeyCode.S, s);
    }

    [TestMethod]
    public void EveryDefaultHotkeyOfEveryLayoutHasAStroke()
    {
        foreach (KeyboardLayout layout in Enum.GetValues<KeyboardLayout>())
        {
            foreach ((string name, SortedSet<Hotkey> hotkeys) in new HotkeySets(layout))
            {
                foreach (Hotkey hotkey in hotkeys)
                    Assert.IsTrue(EditorKeyMap.TryCreateStroke(hotkey.Keys, out _), $"{layout}: {name} {hotkey}");
            }
        }
    }

    [TestMethod]
    public void AStrokeHasTheModifiersOfTheKey_AndTheKindCharacter()
    {
        Assert.IsTrue(EditorKeyMap.TryCreateStroke(EditorKey.Control | EditorKey.Shift | EditorKey.Alt | EditorKey.Oemplus, out KeyStroke stroke));
        Assert.AreEqual(KeyCode.Equals, stroke.Key);
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt, stroke.Modifiers);
        Assert.AreEqual(KeyStrokeKind.Character, stroke.Kind);
        Assert.IsFalse(EditorKeyMap.TryCreateStroke(EditorKey.Control | EditorKey.Capital, out _));
    }
}
