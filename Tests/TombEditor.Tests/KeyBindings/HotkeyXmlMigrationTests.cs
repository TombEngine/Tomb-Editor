using Nickelony.Toolkit.KeyBindings;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using TombEditor.Commands;
using TombEditor.Tests.Characterization;
using TombLib.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The migration of the hotkeys of the XML configuration to the overrides of the key bindings, rule by rule (the rules are the list in the remarks of
/// <see cref="HotkeyXmlMigration"/>), on the fixtures of the characterization tests and on small samples.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class HotkeyXmlMigrationTests
{
    // The names that a machine with a US keyboard gives to keys, so that no test depends on the layout of the machine that runs it.
    private static readonly Dictionary<EditorKey, string> s_names = Hotkey.FriendlyKeyNameTable
        .Where(static pair => pair.Value.Length > 0 && !pair.Key.ToString().StartsWith("Oem", StringComparison.Ordinal))
        .ToDictionary(static pair => pair.Key, static pair => pair.Value);

    [TestMethod]
    public void NothingCustomizedMeansNoOverride_ForTheDefaultFixtureAndForNoElement()
    {
        Assert.AreEqual(0, Convert(Fixture("default"), KeyboardLayout.Qwerty).Overrides.Count);
        Assert.AreEqual(0, Convert(Fixture("default"), KeyboardLayout.Azerty).Overrides.Count, "UseDefault is the default of whatever layout the machine has.");
        Assert.AreEqual(0, Convert(Fixture("default"), KeyboardLayout.Qwerty).Warnings.Count);
        Assert.AreEqual(0, HotkeyXmlMigration.Convert(null, KeyboardLayout.Qwerty, s_names).Overrides.Count, "A file with no UI_Hotkeys element has no override.");
    }

    [TestMethod]
    public void TheCustomizedFixtureGivesTheFiveCustomizedCommands_AndTakesTheirKeysFromTheDefaultsOfTwoOthers()
    {
        // customized.xml remaps Undo to Ctrl+Shift+U (the default of NewRoomUp), removes the keys of Redo, gives SaveLevel a second key, moves SwitchLightingMode to F9 and gives AddItem
        // Ctrl+Alt+I (the default of AverageFloor). The user's keys win over the defaults, so the two commands whose default was taken lose it.
        HotkeyMigrationResult result = Convert(Fixture("customized"), KeyboardLayout.Qwerty);

        CollectionAssert.AreEqual(
            new[] { "AddItem", "AverageFloor", "NewRoomUp", "Redo", "SaveLevel", "SwitchLightingMode", "Undo" },
            result.Overrides.Select(binding => binding.CommandId).ToArray());

        AssertChords(result, "AddItem", Chord(KeyCode.I, KeyModifiers.Control | KeyModifiers.Alt));
        AssertChords(result, "Redo");
        AssertChords(result, "SaveLevel", Chord(KeyCode.F12), Chord(KeyCode.S, KeyModifiers.Control));
        AssertChords(result, "SwitchLightingMode", Chord(KeyCode.F9));
        AssertChords(result, "Undo", Chord(KeyCode.U, KeyModifiers.Control | KeyModifiers.Shift));
        AssertChords(result, "AverageFloor");
        AssertChords(result, "NewRoomUp");

        Assert.AreEqual(2, result.Warnings.Count, string.Join(Environment.NewLine, result.Warnings));
        Assert.IsTrue(result.Warnings.All(warning => warning.Contains("lost it", StringComparison.Ordinal)));
    }

    [DataTestMethod]
    [DataRow("customized")]
    [DataRow("azerty")]
    public void EveryKeyOfAFixtureEndsUpAsTheSameChordOnTheSameCommand_ExceptTheKeysThatAWarningNames(string sample)
    {
        // The loader of the XML is the reference: for each command, the keys that the loader gives (explicit or the default of this machine's layout), mapped to
        // chords, are the keys that the migration leaves (its override, or the default of the layout). The commands that differ are exactly those that lost a key to another command.
        KeyboardLayout layout = KeyboardLayoutDetector.KeyboardLayout;
        HotkeyMigrationResult result = Convert(Fixture(sample), layout);
        HotkeySets loaded = LoadWithTheLoader(sample);
        var defaults = new HotkeySets(layout);
        var differing = new SortedSet<string>(StringComparer.Ordinal);

        foreach (CommandObj command in CommandHandler.Commands)
        {
            HashSet<KeyChord> expected = [.. loaded[command.Name].Select(hotkey => ChordOf(hotkey.Keys))];
            MigratedBinding? binding = result.Overrides.SingleOrDefault(item => item.CommandId == command.Name);
            HashSet<KeyChord> actual = binding is null ? [.. defaults[command.Name].Select(hotkey => ChordOf(hotkey.Keys))] : [.. binding.Chords];

            if (!actual.SetEquals(expected))
                differing.Add(command.Name);
        }

        SortedSet<string> lost = [.. result.Warnings.Select(warning => LostCommand().Match(warning)).Where(static match => match.Success).Select(static match => match.Groups["name"].Value)];

        Assert.IsTrue(result.Overrides.Count > 0, sample + " customizes commands.");
        CollectionAssert.AreEqual(lost.ToArray(), differing.ToArray(), "Only the commands that a warning names may differ from what the loader gives: " + string.Join(" | ", result.Warnings));
    }

    [TestMethod]
    public void TheAzertyFixtureOnAnAzertyMachineHasOnlyTheRemappedKey()
    {
        // azerty.xml holds the AZERTY defaults as explicit keys plus ResetCamera on F10: on an AZERTY machine the explicit sets equal the defaults and are no override.
        HotkeyMigrationResult result = Convert(Fixture("azerty"), KeyboardLayout.Azerty);

        CollectionAssert.AreEqual(new[] { "ResetCamera" }, result.Overrides.Select(binding => binding.CommandId).ToArray());
        AssertChords(result, "ResetCamera", Chord(KeyCode.F10));
        Assert.AreEqual(0, result.Warnings.Count);
    }

    [TestMethod]
    public void TheAzertyFixtureOnAQwertyMachineKeepsEveryExplicitKey()
    {
        // The explicit keys differ from the QWERTY defaults, so they are overrides: Undo is Ctrl+W, SelectAll is Ctrl+Q.
        HotkeyMigrationResult result = Convert(Fixture("azerty"), KeyboardLayout.Qwerty);

        AssertChords(result, "Undo", Chord(KeyCode.W, KeyModifiers.Control));
        AssertChords(result, "SelectAll", Chord(KeyCode.Q, KeyModifiers.Control));
        AssertChords(result, "ResetCamera", Chord(KeyCode.F10));
    }

    [TestMethod]
    public void UseDefaultInAnyCaseAndASetWithoutTheAttributeAreNoOverride_TheSecondIsLogged()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="Undo" Hotkeys="usedefault" /><HotkeySet CommandName="Redo" Hotkeys="USEDEFAULT" /><HotkeySet CommandName="Delete" />""");

        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(1, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "Delete");
    }

    [TestMethod]
    public void AnEmptyHotkeysAttributeRemovesTheKeysOfTheCommand()
    {
        // Hotkeys="" is not UseDefault: the user removed every key, so the command gets an override with no chord (the key bindings read an empty list as unbound).
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="Undo" Hotkeys="" />""");

        AssertChords(result, "Undo");
        Assert.AreEqual(1, result.Overrides.Count);
        Assert.AreEqual(0, result.Warnings.Count);
    }

    [TestMethod]
    public void ASetThatEqualsTheDefaultOfTheLayoutIsNoOverride_WhateverItsSpelling()
    {
        // Undo is Ctrl+Z on QWERTY; a different case and order of the parts is the same set. AddPortal is P. A command with no default key and an empty list equals its default.
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="Undo" Hotkeys="ctrl+z" /><HotkeySet CommandName="AddPortal" Hotkeys="P" /><HotkeySet CommandName="AddItem" Hotkeys="" />""");

        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(0, result.Warnings.Count);
    }

    [TestMethod]
    public void ATwoKeyCommandThatKeepsOneDefaultKeyIsAnOverrideWithThatKey()
    {
        // SwitchBlendMode has Shift+NumPad1 and Shift+1 by default; the user keeps only the second.
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="SwitchBlendMode" Hotkeys="Shift+1" />""");

        AssertChords(result, "SwitchBlendMode", Chord(KeyCode.D1, KeyModifiers.Shift));
    }

    [TestMethod]
    public void ACtrlPlusKeyKeepsItsPlus()
    {
        // The text that the editor writes for the key that a machine names '+' is "Ctrl++". With the name table of such a machine, and with a table that has no such key, the
        // chord is Ctrl+Equals: Oemplus is the key of the plus on the layouts that have it, and the key bindings name that key by its unshifted US character.
        var plusNames = new Dictionary<EditorKey, string>(s_names) { [EditorKey.Oemplus] = "+" };

        AssertChords(Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl++" />""", names: plusNames), "AddItem", Chord(KeyCode.Equals, KeyModifiers.Control));
        AssertChords(Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl++" />"""), "AddItem", Chord(KeyCode.Equals, KeyModifiers.Control));
    }

    [TestMethod]
    public void AnInvalidKeyIsSkippedWithAWarning_AndTheOtherKeysOfTheCommandStay()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+NoSuchKey, F9, Alt+Nothing" />""");

        AssertChords(result, "AddItem", Chord(KeyCode.F9));
        Assert.AreEqual(2, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "Ctrl+NoSuchKey");
        StringAssert.Contains(result.Warnings[1], "Alt+Nothing");
    }

    [DataTestMethod]
    [DataRow("CapsLock")]
    [DataRow("ScrollLock")]
    [DataRow("NumLock")]
    public void AKeyThatTheKeyBindingsCannotHoldIsDroppedWithAWarning(string key)
    {
        // The key bindings have no lock keys. The other keys of the set stay; a set that holds only such keys is an override with no key (Undo has a default key, so that is a change).
        HotkeyMigrationResult both = Convert($"""<HotkeySet CommandName="AddItem" Hotkeys="{key}, F9" />""");
        HotkeyMigrationResult only = Convert($"""<HotkeySet CommandName="Undo" Hotkeys="{key}" />""");

        AssertChords(both, "AddItem", Chord(KeyCode.F9));
        AssertChords(only, "Undo");
        Assert.AreEqual(1, both.Warnings.Count);
        StringAssert.Contains(both.Warnings[0], "cannot hold");
    }

    [DataTestMethod]
    [DataRow("Left")]
    [DataRow("Up")]
    [DataRow("PageUp")]
    [DataRow("PageDown")]
    public void ACameraKeyWithNoModifierIsDroppedBecauseTheEditorNeverRanItAsAHotkey(string key)
    {
        HotkeyMigrationResult result = Convert($"""<HotkeySet CommandName="AddItem" Hotkeys="{key}, Ctrl+Shift+{key}" />""");

        AssertChords(result, "AddItem", Chord(Enum.Parse<KeyCode>(key), KeyModifiers.Control | KeyModifiers.Shift));
        Assert.AreEqual(1, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "camera key");
    }

    [TestMethod]
    public void AHotkeyWithNoKeyIsDropped_AndTheSameKeyTwiceIsOne()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+, F9, Enter, Return" />""");

        // The keys of a set are in the order of their codes, as the loader keeps them: Enter (13) before F9 (120).
        AssertChords(result, "AddItem", Chord(KeyCode.Enter), Chord(KeyCode.F9));
        Assert.AreEqual(1, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "has no key");
    }

    [TestMethod]
    public void TwoCommandsOfTheFileOnOneChordKeepTheOneThatComesFirstByCategoryAndName()
    {
        // F9 for Undo (General), SaveLevel (File), AddMemo and AddItem (both Objects): General comes before File and File before Objects, and AddItem before AddMemo by name.
        HotkeyMigrationResult result = Convert(
            """<HotkeySet CommandName="AddMemo" Hotkeys="F9" /><HotkeySet CommandName="AddItem" Hotkeys="F9" /><HotkeySet CommandName="SaveLevel" Hotkeys="F9" /><HotkeySet CommandName="Undo" Hotkeys="F9" />""");

        // SaveLevel loses its default key too (its set is the user's F9, which it lost), so it is an override with no key; AddItem and AddMemo have no default key, so losing F9 leaves them
        // as they are by default and they are no override at all.
        AssertChords(result, "Undo", Chord(KeyCode.F9));
        AssertChords(result, "SaveLevel");
        Assert.AreEqual(2, result.Overrides.Count);
        Assert.AreEqual(3, result.Warnings.Count);
        Assert.IsTrue(result.Warnings.All(warning => warning.Contains("'Undo'", StringComparison.Ordinal)));

        HotkeyMigrationResult sameCategory = Convert("""<HotkeySet CommandName="AddMemo" Hotkeys="F9" /><HotkeySet CommandName="AddItem" Hotkeys="F9" />""");

        AssertChords(sameCategory, "AddItem", Chord(KeyCode.F9));
        Assert.AreEqual(1, sameCategory.Overrides.Count, "AddMemo lost F9 and has no default key.");
    }

    [TestMethod]
    public void AKeyOfTheFileWinsOverTheDefaultOfACommandThatTheFileDoesNotCustomize()
    {
        // SaveLevel is Ctrl+S by default. AddItem is Objects, after File, but its set is the user's, so it keeps the chord and SaveLevel loses it, with a warning.
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+S" />""");

        AssertChords(result, "AddItem", Chord(KeyCode.S, KeyModifiers.Control));
        AssertChords(result, "SaveLevel");
        Assert.AreEqual(1, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "'SaveLevel'");
    }

    [TestMethod]
    public void AnUnknownCommandAndASetWithoutACommandAreSkippedWithAWarning()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="NoSuchCommand" Hotkeys="F9" /><HotkeySet Hotkeys="F8" />""");

        Assert.AreEqual(0, result.Overrides.Count);
        Assert.AreEqual(2, result.Warnings.Count);
    }

    [TestMethod]
    public void ACommandThatWasRemovedIsSkippedSilentlyWhenItKeptItsDefault_AndWithAWarningWhenTheUserSetKeys()
    {
        // A file that an older version saved names every command of that version, the commands that were removed since among them.
        HotkeyMigrationResult kept = Convert("""<HotkeySet CommandName="RemovedLongAgo" Hotkeys="UseDefault" />""");

        Assert.AreEqual(0, kept.Overrides.Count);
        Assert.AreEqual(0, kept.Warnings.Count, string.Join(Environment.NewLine, kept.Warnings));

        HotkeyMigrationResult customized = Convert("""<HotkeySet CommandName="RemovedLongAgo" Hotkeys="F9" />""");

        Assert.AreEqual(0, customized.Overrides.Count);
        Assert.AreEqual(1, customized.Warnings.Count);
    }

    [TestMethod]
    public void TheKeysThatTheUserSetForTheRemovedMenuSearchAreTheKeysOfTheCommandPalette()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="SearchMenus" Hotkeys="UseDefault" /><HotkeySet CommandName="SearchMenus" Hotkeys="F9" />""");

        Assert.AreEqual(0, result.Warnings.Count, string.Join(Environment.NewLine, result.Warnings));
        Assert.AreEqual(CommandPaletteCommand.Name, result.Overrides.Single().CommandId);
        Assert.AreEqual(1, result.Overrides.Single().Chords.Count);
    }

    [TestMethod]
    public void TheLastExplicitSetOfACommandCounts_AndAUseDefaultAfterItChangesNothing_AsInTheLoader()
    {
        // The loader replaces an explicit set by a later explicit set and skips a UseDefault, so F11 stays for SwitchBlendMode and F9 replaces F8 for AddItem.
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="F8" /><HotkeySet CommandName="AddItem" Hotkeys="F9" /><HotkeySet CommandName="SwitchBlendMode" Hotkeys="F11" /><HotkeySet CommandName="SwitchBlendMode" Hotkeys="UseDefault" />""");

        AssertChords(result, "AddItem", Chord(KeyCode.F9));
        AssertChords(result, "SwitchBlendMode", Chord(KeyCode.F11));
        Assert.AreEqual(2, result.Overrides.Count);
    }

    [TestMethod]
    public void AnElementOfAnyNameAndDepthUnderTheElementIsReadAsTheLoaderReadsIt()
    {
        // The loader looks at every element under UI_Hotkeys, whatever its name; only a hand-edited file has any other.
        HotkeyMigrationResult result = Convert("""<Other CommandName="AddItem" Hotkeys="F9"><HotkeySet CommandName="AddMemo" Hotkeys="F12" /></Other>""");

        AssertChords(result, "AddItem", Chord(KeyCode.F9));
        AssertChords(result, "AddMemo", Chord(KeyCode.F12));
    }

    [DataTestMethod]
    [DataRow("LWin")]
    [DataRow("RWin")]
    public void TheWindowsKeysAreDroppedWithAWarning(string key)
    {
        // The legacy filter could run them, but the key bindings have no key for them (the Windows key is a modifier there).
        HotkeyMigrationResult result = Convert($"""<HotkeySet CommandName="AddItem" Hotkeys="{key}, F9" />""");

        AssertChords(result, "AddItem", Chord(KeyCode.F9));
        Assert.AreEqual(1, result.Warnings.Count);
        StringAssert.Contains(result.Warnings[0], "cannot hold");
    }
    [TestMethod]
    public void TheOemKeysAreMappedByTheUnshiftedUsCharacter()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Oemplus, Ctrl+OemMinus, Shift+Oem3, Alt+Oem5, Oem4, Oem6, Oem1, Oem7, Oem2, Oemcomma, OemPeriod, Oem102" />""");

        CollectionAssert.AreEquivalent(
            new[]
            {
                Chord(KeyCode.Equals),
                Chord(KeyCode.Minus, KeyModifiers.Control),
                Chord(KeyCode.Grave, KeyModifiers.Shift),
                Chord(KeyCode.Backslash, KeyModifiers.Alt),
                Chord(KeyCode.LeftBracket),
                Chord(KeyCode.RightBracket),
                Chord(KeyCode.Semicolon),
                Chord(KeyCode.Apostrophe),
                Chord(KeyCode.Slash),
                Chord(KeyCode.Comma),
                Chord(KeyCode.Period),
                Chord(KeyCode.IntlBackslash)
            },
            result.Overrides.Single(binding => binding.CommandId == "AddItem").Chords.ToArray());
    }

    [TestMethod]
    public void TheMigratedStrokesAreOfTheKindCharacter()
    {
        HotkeyMigrationResult result = Convert("""<HotkeySet CommandName="AddItem" Hotkeys="Ctrl+Shift+Alt+Q" />""");
        KeyStroke stroke = result.Overrides.Single().Chords.Single().Strokes[0];

        Assert.AreEqual(KeyStrokeKind.Character, stroke.Kind);
        Assert.AreEqual(KeyCode.Q, stroke.Key);
        Assert.AreEqual(KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt, stroke.Modifiers);
    }

    [TestMethod]
    public void TheMigrationIsAPureFunctionOfItsInputs()
    {
        XElement element = Fixture("customized");
        string before = element.ToString(SaveOptions.DisableFormatting);

        HotkeyMigrationResult first = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);
        HotkeyMigrationResult second = HotkeyXmlMigration.Convert(element, KeyboardLayout.Qwerty, s_names);

        Assert.AreEqual(before, element.ToString(SaveOptions.DisableFormatting), "The element is not changed.");
        CollectionAssert.AreEqual(first.Overrides.Select(binding => binding.CommandId).ToArray(), second.Overrides.Select(binding => binding.CommandId).ToArray());
        CollectionAssert.AreEqual(first.Warnings.ToArray(), second.Warnings.ToArray());
    }

    private static HotkeyMigrationResult Convert(string hotkeySets, KeyboardLayout layout = KeyboardLayout.Qwerty, IReadOnlyDictionary<EditorKey, string>? names = null)
        => Convert(XElement.Parse($"<UI_Hotkeys>{hotkeySets}</UI_Hotkeys>"), layout, names);

    private static HotkeyMigrationResult Convert(XElement element, KeyboardLayout layout, IReadOnlyDictionary<EditorKey, string>? names = null)
        => HotkeyXmlMigration.Convert(element, layout, names ?? s_names);

    private static XElement Fixture(string sample)
        => XDocument.Load(Path.Combine(CharacterizationPaths.HotkeyFixtures, sample + ".xml")).Root?.Element("UI_Hotkeys") ?? throw new AssertFailedException(sample + " has no UI_Hotkeys element.");

    private static HotkeySets LoadWithTheLoader(string sample)
    {
        using FileStream stream = File.OpenRead(Path.Combine(CharacterizationPaths.HotkeyFixtures, sample + ".xml"));

        return new Configuration().Load<Configuration>(stream).UI_Hotkeys;
    }

    private static KeyChord Chord(KeyCode key, KeyModifiers modifiers = KeyModifiers.None)
        => new(new KeyStroke(key, modifiers, KeyStrokeKind.Character));

    private static KeyChord ChordOf(EditorKey keys)
        => EditorKeyMap.TryCreateStroke(keys, out KeyStroke stroke) ? new KeyChord(stroke) : throw new AssertFailedException("The key " + keys + " has no stroke.");

    private static void AssertChords(HotkeyMigrationResult result, string command, params KeyChord[] expected)
    {
        MigratedBinding? binding = result.Overrides.SingleOrDefault(item => item.CommandId == command);

        Assert.IsNotNull(binding, "There is no override for " + command + ": " + string.Join(", ", result.Overrides.Select(item => item.CommandId)));
        CollectionAssert.AreEqual(expected, binding.Chords.ToArray(), command);
    }

    [GeneratedRegex("of '(?<name>[^']+)' is also the key of")]
    private static partial Regex LostCommand();
}
