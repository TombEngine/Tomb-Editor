using Nickelony.Toolkit.KeyBindings;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TombEditor.Commands;
using TombLib.Input;
using TombLib.WPF.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The migration against the OLD loader (<see cref="LegacyHotkeyLoaderOracle"/>, a frozen copy of the loader as it was before its bugs were fixed) over synthesized hand-edited files:
/// for every command, the keys that the old loader gave are the keys that the migration leaves, except for the divergences that are listed here, each with the reason.
/// </summary>
/// <remarks>
/// <para>The documented differences, and nothing else, are allowed:</para>
/// <list type="bullet">
/// <item><description><b>D1, keys the key bindings cannot hold</b> (CapsLock, ScrollLock, NumLock, LWin, RWin): the old loader kept them, the migration drops them with a warning.</description></item>
/// <item><description><b>D2, camera keys</b> (an arrow, PageUp or PageDown with no modifier): kept by the old loader, which never ran them as hotkeys; dropped with a warning.</description></item>
/// <item><description><b>D3, a chord that two commands share</b>: the old editor ran both commands, the migration gives it to one (the rule in <see cref="HotkeyXmlMigration"/>), with a warning that names the loser.</description></item>
/// <item><description><b>F1, the plus key</b> (<c>Ctrl++</c>): the old loader read <c>Ctrl</c> alone and lost the key; fixed.</description></item>
/// <item><description><b>F2, an invalid key</b>: the old loader stored <see langword="null"/> for the command (and the next key press threw); the migration leaves the other keys of the command and warns.</description></item>
/// <item><description><b>F3, a set without its Hotkeys attribute</b>: the old loader threw (and the whole configuration fell back to its defaults); the migration reads it as the default and warns.</description></item>
/// <item><description><b>F4, a set without a command name</b>: the old loader threw; the migration skips it and warns.</description></item>
/// <item><description><b>F5, a list without the space of its separator</b> (<c>F9,F10</c>): the old loader or'ed the two key codes into F10; it is no key now (decision H.18).</description></item>
/// </list>
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class HotkeyLoaderDifferentialTests
{
    // No OEM names, so that no sample depends on the keyboard layout of the machine; one sample adds the name of an OEM key itself.
    private static readonly Dictionary<EditorKey, string> s_names = Hotkey.FriendlyKeyNameTable
        .Where(static pair => !pair.Key.ToString().StartsWith("Oem", StringComparison.Ordinal))
        .ToDictionary(static pair => pair.Key, static pair => pair.Value);

    private static readonly Dictionary<EditorKey, string> s_namesWithEquals = new(s_names) { [EditorKey.Oemplus] = "=", [EditorKey.OemMinus] = "-" };

    // Name, the sets as XML, and the substrings that every warning must contain one of (an empty list: no warning at all).
    private static readonly (string Name, string Sets, string[] Warnings)[] s_samples =
    [
        ("a later explicit set replaces an earlier one", """<HotkeySet CommandName="AddItem" Hotkeys="F8" /><HotkeySet CommandName="AddItem" Hotkeys="F9" />""", []),
        ("UseDefault after an explicit set changes nothing", """<HotkeySet CommandName="SwitchBlendMode" Hotkeys="F11" /><HotkeySet CommandName="SwitchBlendMode" Hotkeys="UseDefault" />""", []),
        ("UseDefault before an explicit set", """<HotkeySet CommandName="AddMemo" Hotkeys="UseDefault" /><HotkeySet CommandName="AddMemo" Hotkeys="F12" />""", []),
        ("an explicit set equal to the default after an explicit set", """<HotkeySet CommandName="Undo" Hotkeys="F10" /><HotkeySet CommandName="Undo" Hotkeys="Ctrl+Z" />""", []),
        ("command names in any case", """<HotkeySet CommandName="additem" Hotkeys="F9" /><HotkeySet CommandName="ADDMEMO" Hotkeys="ctrl+shift+f9" />""", []),
        ("an empty and a blank list", """<HotkeySet CommandName="Undo" Hotkeys="" /><HotkeySet CommandName="Redo" Hotkeys="   " />""", []),
        ("the keys the key bindings cannot hold (D1)", """<HotkeySet CommandName="AddItem" Hotkeys="CapsLock, F9" /><HotkeySet CommandName="Undo" Hotkeys="ScrollLock" /><HotkeySet CommandName="AddMemo" Hotkeys="NumLock" /><HotkeySet CommandName="AddSink" Hotkeys="LWin" /><HotkeySet CommandName="AddFogBulb" Hotkeys="Ctrl+RWin, Shift+F8" />""", ["cannot hold"]),
        ("the camera keys (D2)", """<HotkeySet CommandName="AddItem" Hotkeys="Left, Ctrl+Shift+Left, PageUp, Shift+PageDown" />""", ["camera key"]),
        ("aliases and numbers", """<HotkeySet CommandName="AddItem" Hotkeys="Return, F11, Ctrl+Shift+65, Alt+66" />""", []),
        ("elements of another name and depth", """<Other CommandName="AddItem" Hotkeys="F9"><HotkeySet CommandName="AddMemo" Hotkeys="F12" /></Other>""", []),
        ("an unknown command", """<HotkeySet CommandName="NoSuchCommand" Hotkeys="F9" />""", ["unknown command"]),
        ("a set that equals the default", """<HotkeySet CommandName="Undo" Hotkeys="Ctrl+Z" /><HotkeySet CommandName="AddPortal" Hotkeys="P" />""", []),
        ("several modifiers and a name from the table", """<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+Shift+Alt+A, Shift+B, PageDown+Ctrl+Shift, NumPadPlus" />""", []),
        ("a chord that two commands share (D3)", """<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+S" /><HotkeySet CommandName="AddMemo" Hotkeys="F9" /><HotkeySet CommandName="AddSink" Hotkeys="F9" />""", ["lost it"]),
        ("the names of the OEM keys of the machine", """<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+=, Alt+-" />""", []),
    ];

    /// <summary>Gets the names of the samples.</summary>
    public static IEnumerable<object[]> SampleNames
        => s_samples.Select(static sample => new object[] { sample.Name });

    [DataTestMethod]
    [DynamicData(nameof(SampleNames), DynamicDataSourceType.Property)]
    public void TheMigrationLeavesTheKeysThatTheOldLoaderGave_ExceptForTheDocumentedDivergences(string name)
    {
        (string _, string sets, string[] allowedWarnings) = s_samples.Single(sample => sample.Name == name);
        IReadOnlyDictionary<EditorKey, string> names = name.Contains("OEM", StringComparison.Ordinal) ? s_namesWithEquals : s_names;
        XElement element = XElement.Parse($"<UI_Hotkeys>{sets}</UI_Hotkeys>");
        KeyboardLayout layout = KeyboardLayout.Qwerty;

        LegacyHotkeyLoaderOracle.Outcome oracle = LegacyHotkeyLoaderOracle.Load(element, layout, names);
        HotkeyMigrationResult result = HotkeyXmlMigration.Convert(element, layout, names);

        Assert.IsNull(oracle.Failure, "These samples load with the old loader: " + oracle.Failure);
        Assert.IsFalse(oracle.Sets.Values.Any(static set => set is null), "These samples hold no invalid key.");

        foreach (string warning in result.Warnings)
            Assert.IsTrue(allowedWarnings.Any(allowed => warning.Contains(allowed, StringComparison.Ordinal)), "A warning that the sample does not document: " + warning);

        if (allowedWarnings.Length > 0)
            Assert.IsTrue(result.Warnings.Count > 0, "The documented warning did not come.");

        SortedSet<string> lost = [.. result.Warnings.Select(static warning => LostCommand().Match(warning)).Where(static match => match.Success).Select(static match => match.Groups["name"].Value)];
        var defaults = new HotkeySets(layout);

        foreach (CommandObj command in CommandHandler.Commands)
        {
            HashSet<KeyChord> expected = [.. ChordsOfTheOldLoader(oracle.Sets[command.Name])];
            MigratedBinding? binding = result.Overrides.SingleOrDefault(item => item.CommandId == command.Name);
            HashSet<KeyChord> actual = binding is null ? [.. ChordsOfTheOldLoader(defaults[command.Name])] : [.. binding.Chords];

            if (lost.Contains(command.Name))
                Assert.IsFalse(actual.SetEquals(expected), command.Name + " lost a key, so it differs.");
            else
                Assert.IsTrue(actual.SetEquals(expected), $"{command.Name}: the migration leaves {string.Join(", ", actual)}, the old loader gave {string.Join(", ", expected)}");
        }
    }

    [TestMethod]
    public void F1_ThePlusKeyWasLostByTheOldLoaderAndIsKept()
    {
        XElement element = Parse("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl++" />""");

        CollectionAssert.AreEqual(new[] { EditorKey.Control }, LegacyHotkeyLoaderOracle.Load(element, KeyboardLayout.Qwerty, s_names).Sets["AddItem"].Select(static hotkey => hotkey.Keys).ToArray());
        CollectionAssert.AreEqual(new[] { Chord(KeyCode.Equals, KeyModifiers.Control) }, HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names).Overrides.Single().Chords.ToArray());
    }

    [TestMethod]
    public void F2_AnInvalidKeyStoredNullInTheOldLoaderAndIsLeftOut()
    {
        XElement element = Parse("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+NoSuchKey, F9" />""");
        HotkeyMigrationResult result = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);

        Assert.IsNull(LegacyHotkeyLoaderOracle.Load(element, KeyboardLayout.Qwerty, s_names).Sets["AddItem"], "The old loader stored null for the command.");
        CollectionAssert.AreEqual(new[] { Chord(KeyCode.F9) }, result.Overrides.Single().Chords.ToArray());
        Assert.AreEqual(1, result.Warnings.Count);
    }

    [TestMethod]
    public void F3_ASetWithoutItsHotkeysAttributeThrewInTheOldLoaderAndIsTheDefault()
    {
        XElement element = Parse("""<HotkeySet CommandName="AddItem" />""");
        HotkeyMigrationResult result = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);

        Assert.IsInstanceOfType(LegacyHotkeyLoaderOracle.Load(element, KeyboardLayout.Qwerty, s_names).Failure, typeof(NullReferenceException));
        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(1, result.Warnings.Count);
    }

    [TestMethod]
    public void F4_ASetWithoutACommandNameThrewInTheOldLoaderAndIsSkipped()
    {
        XElement element = Parse("""<HotkeySet Hotkeys="F8" />""");
        HotkeyMigrationResult result = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);

        Assert.IsInstanceOfType(LegacyHotkeyLoaderOracle.Load(element, KeyboardLayout.Qwerty, s_names).Failure, typeof(ArgumentNullException));
        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(1, result.Warnings.Count);
    }

    [TestMethod]
    public void F5_AListWithoutTheSpaceOfItsSeparatorWasOredIntoF10AndIsNoKey()
    {
        // 0x78 | 0x79 is 0x79, F10: the old loader gave F10 and the migration drops the text (decision H.18).
        XElement element = Parse("""<HotkeySet CommandName="AddItem" Hotkeys="F9,F10" />""");
        HotkeyMigrationResult result = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);

        CollectionAssert.AreEqual(new[] { EditorKey.F10 }, LegacyHotkeyLoaderOracle.Load(element, KeyboardLayout.Qwerty, s_names).Sets["AddItem"].Select(static hotkey => hotkey.Keys).ToArray());
        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(1, result.Warnings.Count);
    }

    private static XElement Parse(string sets)
        => XElement.Parse($"<UI_Hotkeys>{sets}</UI_Hotkeys>");

    private static KeyChord Chord(KeyCode key, KeyModifiers modifiers = KeyModifiers.None)
        => new(new KeyStroke(key, modifiers, KeyStrokeKind.Character));

    // What the old loader's keys come to as chords: the keys that D1 and D2 name are not chords of the migration.
    private static IEnumerable<KeyChord> ChordsOfTheOldLoader(IEnumerable<Hotkey> hotkeys)
    {
        foreach (Hotkey hotkey in hotkeys)
        {
            if (hotkey.MainKey == EditorKey.None || KeyboardInput.DirectionalCameraKeys.Contains(hotkey.Keys))
                continue;

            if (EditorKeyMap.TryCreateStroke(hotkey.Keys, out KeyStroke stroke))
                yield return new KeyChord(stroke);
        }
    }

    [GeneratedRegex("of '(?<name>[^']+)' is also the key of")]
    private static partial Regex LostCommand();
}
