using System.IO;
using System.Text;
using TombEditor.Commands;
using TombLib.Input;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// What the loader of <c>UI_Hotkeys</c> does with the odd inputs that a migration to JSON must either keep or fix on purpose: OEM keys, the friendly key
/// names, the aliases, unknown commands, invalid key strings and an empty element. The three loader bugs of the log (the plus key, an invalid key, a set without its
/// attribute) were fixed on purpose in the step that migrates the keys; the tests that froze them now pin the fixed behavior and say so.
/// </summary>
[TestClass]
[DoNotParallelize]
public class HotkeyLoaderTests
{
    [TestMethod]
    public void AnOemKeyLoadsByItsEnumName()
    {
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="RotateTexture" Hotkeys="Oemplus, Ctrl+Oemplus, Shift+Oem5" />""");

        CollectionAssert.AreEqual(
            new[] { EditorKey.Control | EditorKey.Oemplus, EditorKey.Shift | EditorKey.Oem5, EditorKey.Oemplus }.OrderBy(key => (uint)key).ToArray(),
            configuration.UI_Hotkeys["RotateTexture"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void ABindingWithAPlusKeyKeepsItsKey()
    {
        // FIXED (was a known bug): Hotkey.FromString split the text at every '+' and dropped the empty parts, so "Ctrl++" (the text that Hotkey.ToString writes for the
        // key that the machine names '+') was read as "Ctrl" alone and the key was lost. A '+' that ends the text after a separator is the key.
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="RotateTexture" Hotkeys="Ctrl++, Shift+Oem5" />""");
        EditorKey plus = Hotkey.FriendlyKeyNameTable.Where(pair => pair.Value == "+").Select(pair => pair.Key).DefaultIfEmpty(EditorKey.Oemplus).First();

        CollectionAssert.AreEqual(
            new[] { EditorKey.Control | plus, EditorKey.Shift | EditorKey.Oem5 }.OrderBy(key => (uint)key).ToArray(),
            configuration.UI_Hotkeys["RotateTexture"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [DataTestMethod]
    [DataRow("Ctrl++", EditorKey.Control | EditorKey.Oemplus)]
    [DataRow("+", EditorKey.Oemplus)]
    [DataRow("Shift+Alt++", EditorKey.Shift | EditorKey.Alt | EditorKey.Oemplus)]
    [DataRow("Ctrl+Shift+S", EditorKey.Control | EditorKey.Shift | EditorKey.S)]
    [DataRow("Ctrl+", EditorKey.Control)]
    public void ThePlusKeyIsReadWhateverTheNamesOfTheMachine(string text, EditorKey expected)
    {
        // The names come in as a table, so this does not depend on the keyboard layout of the machine: with no key that is named '+', the key is Oemplus.
        Assert.IsTrue(HotkeyText.TryParse(text, new Dictionary<EditorKey, string>(), out EditorKey keys, out _));
        Assert.AreEqual(expected, keys);
    }

    [TestMethod]
    public void ThePlusKeyIsTheKeyThatTheTableNamesPlus()
    {
        Assert.IsTrue(HotkeyText.TryParse("Ctrl++", new Dictionary<EditorKey, string> { [EditorKey.Oem5] = "+" }, out EditorKey keys, out _));
        Assert.AreEqual(EditorKey.Control | EditorKey.Oem5, keys);
    }

    [TestMethod]
    public void TheTextOfAnOemHotkeyRoundTripsExactly()
    {
        var hotkey = new Hotkey { Keys = EditorKey.Control | EditorKey.Oemplus };
        string text = hotkey.ToString();

        // The name of the OEM keys comes from the keyboard layout of the machine (MapVirtualKey), so the text is checked against this machine; the plus key round trips too now.
        Assert.AreEqual(hotkey.Keys, Hotkey.FromString(text).Keys, "The text '" + text + "' does not round trip.");
    }

    [TestMethod]
    public void TheFriendlyKeyNamesAndTheAliasesLoad()
    {
        HotkeyConfigurationXml configuration = Load(
            """<HotkeySet CommandName="Undo" Hotkeys="PageDown, Enter, NumPadPlus, NumPad7, Ctrl+Shift+Delete, Control+Alt+Backspace, ScrollLock, CapsLock, 5" />""");

        EditorKey[] expected =
        [
            EditorKey.PageDown,
            EditorKey.Return,
            EditorKey.Add,
            EditorKey.NumPad7,
            EditorKey.Control | EditorKey.Shift | EditorKey.Delete,
            EditorKey.Control | EditorKey.Alt | EditorKey.Back,
            EditorKey.Scroll,
            EditorKey.Capital,
            EditorKey.D5
        ];

        CollectionAssert.AreEqual(expected.OrderBy(key => (uint)key).ToArray(), configuration.UI_Hotkeys["Undo"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void UseDefaultIsReadWhateverItsCase()
    {
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="Undo" Hotkeys="usedefault" />""");

        CollectionAssert.AreEqual(new HotkeySets()["Undo"].ToArray(), configuration.UI_Hotkeys["Undo"].ToArray());
    }

    [TestMethod]
    public void AnUnknownCommandIsIgnored()
    {
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="NoSuchCommand" Hotkeys="Ctrl+F1" /><HotkeySet CommandName="Undo" Hotkeys="F2" />""");

        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count);
        Assert.IsFalse(configuration.UI_Hotkeys.Any(pair => pair.Key == "NoSuchCommand"));
        CollectionAssert.AreEqual(new[] { EditorKey.F2 }, configuration.UI_Hotkeys["Undo"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void AnInvalidKeyIsLeftOutAndTheOtherKeysOfTheCommandStay()
    {
        // FIXED (was a known bug): ParseHotkeys returned null for an invalid key string and ReadXml stored that null for the command, so the next use of UI_Hotkeys["Undo"]
        // threw a NullReferenceException. The invalid key is left out (the log has a warning) and the rest of the command's keys are read.
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="Undo" Hotkeys="Ctrl+NoSuchKey, F9" /><HotkeySet CommandName="Redo" Hotkeys="Ctrl+AlsoNoKey" />""");

        CollectionAssert.AreEqual(new[] { EditorKey.F9 }, configuration.UI_Hotkeys["Undo"].Select(hotkey => hotkey.Keys).ToArray());
        Assert.AreEqual(0, configuration.UI_Hotkeys["Redo"].Count, "A set that holds no valid key leaves the command without a key.");
        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count);
    }

    [TestMethod]
    public void AnInvalidKeyDoesNotResetTheRestOfTheConfiguration()
    {
        HotkeyConfigurationXml configuration = LoadDocument(
            "<Configuration><Editor_AllowMultipleInstances>true</Editor_AllowMultipleInstances><UI_Hotkeys><HotkeySet CommandName=\"Undo\" Hotkeys=\"Ctrl+NoSuchKey\" /></UI_Hotkeys></Configuration>");

        Assert.IsTrue(configuration.Editor_AllowMultipleInstances, "One damaged hotkey set must not make the load fall back to the defaults of every setting.");
    }

    [TestMethod]
    public void TwoKeysWithoutTheSpaceOfTheSeparatorAreNotOneKey()
    {
        // The list is split at a comma and a space (the comma key has a text of its own), so "F9,F10" is one text. The old reader parsed it as the flags of F9 (0x78) and F10 (0x79)
        // or'ed together, which is F10 (0x78 | 0x79 = 0x79), so a user who wrote it without the space had F10. It is no key now; this is the only change that is a loss.
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="Undo" Hotkeys="F9,F10" />""");

        Assert.AreEqual(0, configuration.UI_Hotkeys["Undo"].Count);
    }

    [TestMethod]
    public void AnEmptyElementKeepsTheDefaults()
    {
        HotkeyConfigurationXml configuration = LoadDocument("<Configuration><UI_Hotkeys /></Configuration>");

        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count);

        foreach ((string name, SortedSet<Hotkey> hotkeys) in new HotkeySets())
            CollectionAssert.AreEqual(hotkeys.ToArray(), configuration.UI_Hotkeys[name].ToArray(), name);
    }

    [TestMethod]
    public void ASetWithoutTheHotkeysAttributeMeansTheDefault()
    {
        // FIXED (was a known bug): ReadXml called Equals on the missing attribute, so one bad element failed the load of the whole configuration, which then fell back to the
        // defaults of every setting. A set without the attribute, or without a command name, is not read: the command keeps its default and the next sets are read.
        HotkeyConfigurationXml configuration = Load("""<HotkeySet CommandName="Undo" /><HotkeySet Hotkeys="F2" /><HotkeySet CommandName="Redo" Hotkeys="F3" />""");
        var defaults = new HotkeySets();

        CollectionAssert.AreEqual(defaults["Undo"].ToArray(), configuration.UI_Hotkeys["Undo"].ToArray());
        CollectionAssert.AreEqual(new[] { EditorKey.F3 }, configuration.UI_Hotkeys["Redo"].Select(hotkey => hotkey.Keys).ToArray());
    }

    private static HotkeyConfigurationXml Load(string hotkeySets)
        => LoadDocument($"<Configuration><UI_Hotkeys>{hotkeySets}</UI_Hotkeys></Configuration>");

    private static HotkeyConfigurationXml LoadDocument(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        return HotkeyConfigurationXml.Load(stream);
    }
}
