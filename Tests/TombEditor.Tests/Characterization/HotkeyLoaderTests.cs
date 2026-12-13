using System.IO;
using System.Text;
using TombLib.Input;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// What the existing loader of <c>UI_Hotkeys</c> does with the odd inputs that a migration to JSON must either keep or fix on purpose: OEM keys, the friendly key
/// names, the aliases, unknown commands, invalid key strings and an empty element. The known bugs are frozen here with a comment, not fixed.
/// </summary>
[TestClass]
[DoNotParallelize]
public class HotkeyLoaderTests
{
    [TestMethod]
    public void AnOemKeyLoadsByItsEnumName()
    {
        Configuration configuration = Load("""<HotkeySet CommandName="RotateTexture" Hotkeys="Oemplus, Ctrl+Oemplus, Shift+Oem5" />""");

        CollectionAssert.AreEqual(
            new[] { EditorKey.Control | EditorKey.Oemplus, EditorKey.Shift | EditorKey.Oem5, EditorKey.Oemplus }.OrderBy(key => (uint)key).ToArray(),
            configuration.UI_Hotkeys["RotateTexture"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void ABindingWithAPlusKeyIsLostAsKeyNames()
    {
        // KNOWN BUG, frozen: Hotkey.FromString splits the text at every '+' and drops the empty parts, so "Ctrl++" (the text that Hotkey.ToString writes for the
        // key that the machine names '+') is read as "Ctrl" alone and the key is lost.
        Configuration configuration = Load("""<HotkeySet CommandName="RotateTexture" Hotkeys="Ctrl++" />""");

        CollectionAssert.AreEqual(new[] { EditorKey.Control }, configuration.UI_Hotkeys["RotateTexture"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void TheTextOfAnOemHotkeyRoundTripsExactlyWhenItsKeyNameIsNotAPlus()
    {
        var hotkey = new Hotkey { Keys = EditorKey.Control | EditorKey.Oemplus };
        string text = hotkey.ToString();

        // The name of the OEM keys comes from the keyboard layout of the machine (MapVirtualKey), so the text is checked against this machine.
        if (text.EndsWith("++", StringComparison.Ordinal))
            Assert.AreEqual(EditorKey.Control, Hotkey.FromString(text).Keys, "The known bug of the '+' key (see ABindingWithAPlusKeyIsLostAsKeyNames) is gone: freeze the new behavior.");
        else
            Assert.AreEqual(hotkey.Keys, Hotkey.FromString(text).Keys, "The text '" + text + "' does not round trip.");
    }

    [TestMethod]
    public void TheFriendlyKeyNamesAndTheAliasesLoad()
    {
        Configuration configuration = Load(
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
        Configuration configuration = Load("""<HotkeySet CommandName="Undo" Hotkeys="usedefault" />""");

        CollectionAssert.AreEqual(new HotkeySets()["Undo"].ToArray(), configuration.UI_Hotkeys["Undo"].ToArray());
    }

    [TestMethod]
    public void AnUnknownCommandIsIgnored()
    {
        Configuration configuration = Load("""<HotkeySet CommandName="NoSuchCommand" Hotkeys="Ctrl+F1" /><HotkeySet CommandName="Undo" Hotkeys="F2" />""");

        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count);
        Assert.IsFalse(configuration.UI_Hotkeys.Any(pair => pair.Key == "NoSuchCommand"));
        CollectionAssert.AreEqual(new[] { EditorKey.F2 }, configuration.UI_Hotkeys["Undo"].Select(hotkey => hotkey.Keys).ToArray());
    }

    [TestMethod]
    public void AnInvalidKeyStringStoresNullForTheCommand()
    {
        // KNOWN BUG, frozen: HotkeySets.ParseHotkeys returns null for an invalid key string and ReadXml stores that null for the command, so the next use of
        // UI_Hotkeys["Undo"] throws a NullReferenceException. The user gets no message.
        Configuration configuration = Load("""<HotkeySet CommandName="Undo" Hotkeys="Ctrl+NoSuchKey" />""");

        Assert.IsNull(configuration.UI_Hotkeys["Undo"]);
        Assert.IsNotNull(configuration.UI_Hotkeys["Redo"]);
    }

    [TestMethod]
    public void AnEmptyElementKeepsTheDefaults()
    {
        Configuration configuration = LoadDocument("<Configuration><UI_Hotkeys /></Configuration>");

        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count);

        foreach ((string name, SortedSet<Hotkey> hotkeys) in new HotkeySets())
            CollectionAssert.AreEqual(hotkeys.ToArray(), configuration.UI_Hotkeys[name].ToArray(), name);
    }

    [TestMethod]
    public void ASetWithoutTheHotkeysAttributeCannotBeLoaded()
    {
        // KNOWN BUG, frozen: ReadXml calls hotkeys.Equals(...) on the missing attribute, so one bad element fails the load of the whole configuration.
        InvalidOperationException failure = Assert.ThrowsException<InvalidOperationException>(() => Load("""<HotkeySet CommandName="Undo" />"""));

        Assert.IsInstanceOfType(failure.InnerException, typeof(NullReferenceException));
    }

    private static Configuration Load(string hotkeySets)
        => LoadDocument($"<Configuration><UI_Hotkeys>{hotkeySets}</UI_Hotkeys></Configuration>");

    private static Configuration LoadDocument(string xml)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));

        return new Configuration().Load<Configuration>(stream);
    }
}
