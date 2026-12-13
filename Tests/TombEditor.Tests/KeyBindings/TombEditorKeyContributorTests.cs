using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Characterization;
using TombLib.Input;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// The key bindings that the editor declares for its 340 commands: the defaults of each keyboard layout against the defaults of the old hotkeys, the scope of each command, and
/// the declarations as the key bindings service takes them.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class TombEditorKeyContributorTests
{
    /// <summary>Gets the keyboard layouts.</summary>
    public static IEnumerable<object[]> Layouts
        => [[KeyboardLayout.Qwerty], [KeyboardLayout.Azerty], [KeyboardLayout.Qwertz]];

    // The commands that are Global: every default key of the command, in every layout, has Ctrl or Alt and the old filter of the text inputs lets it run (see IsTextRelevant). The list is
    // pinned on purpose: a command joins it only by a decision.
    private static readonly string[] s_globalCommands =
    [
        "AddBoxVolume", "AddCamera", "AddFlybyCamera", "AddImportedGeometry", "AddSink", "AddSoundSource", "AverageCeiling", "DeleteRooms", "EditObjectTransform",
        "GridWallsIn3", "GridWallsIn5", "LowerED1ClickSmooth", "LowerED4ClickSmooth", "LowerQA1ClickSmooth", "LowerQA4ClickSmooth", "LowerRF1ClickSmooth",
        "LowerRF4ClickSmooth", "LowerWS1ClickSmooth", "LowerWS4ClickSmooth", "MirrorRoomsX", "MoveObjectBack", "MoveObjectDown", "MoveObjectForward", "MoveObjectLeft",
        "MoveObjectRight", "MoveObjectUp", "MoveRoomBack", "MoveRoomDown", "MoveRoomForward", "MoveRoomLeft", "MoveRoomRight", "MoveRoomUp", "NewLevel", "NewRoomDown",
        "QuitEditor", "RaiseED1ClickSmooth", "RaiseED4ClickSmooth", "RaiseQA1ClickSmooth", "RaiseQA4ClickSmooth", "RaiseRF1ClickSmooth", "RaiseRF4ClickSmooth",
        "RaiseWS1ClickSmooth", "RaiseWS4ClickSmooth", "RelocateCamera", "RemapTexture", "RotateObject45", "RotateObject5", "RotateRoomsClockwise", "Search",
        "SearchAndReplaceObjects", "SelectPreviousRoom", "SharpRandomCeilingDown", "SharpRandomFloorDown", "ShowTexturePanel", "SmoothRandomCeilingDown",
        "SmoothRandomFloorDown", "SplitSectorObjectOnSelection", "StampObject", "TextureFloor"
    ];

    [DataTestMethod]
    [DynamicData(nameof(Layouts), DynamicDataSourceType.Property)]
    public void TheDefaultsAreTheDefaultsOfTheLayoutAndTheScopesAreThoseOfTheOldTextRule(KeyboardLayout layout)
    {
        string text = DescribeDeclarations(layout);

        Golden.Verify(GoldenFolder, "defaults." + layout.ToString().ToLowerInvariant(), text);
    }

    [DataTestMethod]
    [DynamicData(nameof(Layouts), DynamicDataSourceType.Property)]
    public void TheDefaultsAreTheDefaultHotkeysOfTheOldTableOfTheLayout(KeyboardLayout layout)
    {
        // The expected files list the default hotkeys of the old table by virtual key code ("Ctrl+S[83]"); here each is turned into a stroke by an independent table of codes.
        string path = Path.Combine(CharacterizationPaths.HotkeyFixtures, $"default.{layout.ToString().ToLowerInvariant()}.expected.txt");
        Dictionary<string, string> expected = File.ReadAllLines(path).Where(static line => line.Length > 0 && line[0] != '#').Select(static line => line.Split(": ", 2)).ToDictionary(static parts => parts[0], static parts => parts[1], StringComparer.Ordinal);
        WorkbenchKeyBinding[] declared = [.. new TombEditorKeyContributor(() => layout).CreateKeyBindings(PrimaryModifierProfile.Windows)];

        Assert.AreEqual(expected.Count, declared.Length, "One declaration for each command.");

        foreach (WorkbenchKeyBinding binding in declared)
        {
            string[] hotkeys = expected[binding.CommandId] == "-" ? [] : expected[binding.CommandId].Split(", ");
            HashSet<string> wanted = [.. hotkeys.Select(ToStrokeText)];
            HashSet<string> actual = [.. binding.DefaultBindings.Select(static chord => chord.ToString())];

            Assert.IsTrue(actual.SetEquals(wanted), $"{layout} {binding.CommandId}: declared {string.Join(", ", actual)}, the old table has {string.Join(", ", wanted)}");
        }
    }

    [TestMethod]
    public void TheGlobalCommandsAreThoseOfThePinnedList()
    {
        string[] actual = [.. new TombEditorKeyContributor(() => KeyboardLayout.Qwerty).CreateKeyBindings(PrimaryModifierProfile.Windows).Where(static binding => binding.Scope == KeyScope.Global).Select(static binding => binding.CommandId).Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(s_globalCommands.Order(StringComparer.Ordinal).ToArray(), actual, "Global: " + string.Join(", ", actual));
    }

    [TestMethod]
    public void AUndoOrSaveInATextBoxStaysWithTheTextBox_AsItDidWithTheOldFilter()
    {
        // The old bit test lets Ctrl+Z, Ctrl+Y, Ctrl+S and Ctrl+O through to a text input, and not Ctrl+N or Ctrl+F: so Undo, Redo, SaveLevel and OpenLevel are Editor, NewLevel is Global.
        Dictionary<string, KeyScope> scopes = new TombEditorKeyContributor(() => KeyboardLayout.Qwerty).CreateKeyBindings(PrimaryModifierProfile.Windows).ToDictionary(static binding => binding.CommandId, static binding => binding.Scope);

        Assert.AreEqual(KeyScope.Editor, scopes["Undo"]);
        Assert.AreEqual(KeyScope.Editor, scopes["Redo"]);
        Assert.AreEqual(KeyScope.Editor, scopes["SaveLevel"]);
        Assert.AreEqual(KeyScope.Editor, scopes["OpenLevel"]);
        Assert.AreEqual(KeyScope.Editor, scopes["Copy"]);
        Assert.AreEqual(KeyScope.Editor, scopes["Delete"], "A plain key is a text key.");
        Assert.AreEqual(KeyScope.Global, scopes["NewLevel"]);
        Assert.AreEqual(KeyScope.Global, scopes["Search"]);
        Assert.AreEqual(KeyScope.Editor, scopes["AddItem"], "A command with no default key is Editor, so a key that the user gives it never takes a key from a text input.");
    }

    [DataTestMethod]
    [DataRow(EditorKey.Control | EditorKey.S, true)]
    [DataRow(EditorKey.Control | EditorKey.O, true)]
    [DataRow(EditorKey.Control | EditorKey.Z, true)]
    [DataRow(EditorKey.Control | EditorKey.Y, true)]
    [DataRow(EditorKey.Control | EditorKey.Shift | EditorKey.S, true)]
    [DataRow(EditorKey.Control | EditorKey.A, true)]
    [DataRow(EditorKey.Control | EditorKey.N, false)]
    [DataRow(EditorKey.Control | EditorKey.F, false)]
    [DataRow(EditorKey.Alt | EditorKey.V, false)]
    [DataRow(EditorKey.Control | EditorKey.Alt | EditorKey.T, false)]
    [DataRow(EditorKey.Shift | EditorKey.Z, true)]
    [DataRow(EditorKey.F5, true)]
    [DataRow(EditorKey.Alt | EditorKey.F4, false)]
    public void TheOldTextRuleIsReproducedAsWritten(EditorKey keyData, bool isTextRelevant)
        => Assert.AreEqual(isTextRelevant, TombEditorKeyContributor.IsTextRelevant(keyData), keyData.ToString());

    [DataTestMethod]
    [DynamicData(nameof(Layouts), DynamicDataSourceType.Property)]
    public void TheKeyBindingsServiceTakesEveryDeclarationOfTheLayout_WithNoSharedChordAndNoUnknownCommand(KeyboardLayout layout)
    {
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-" + Guid.NewGuid().ToString("N") + ".json");
            var services = new ServiceCollection();

            services.AddTombEditor(static () => null, file);

            // The service is built from the declarations of the layout of the test, not of the contributor that the container has for the layout of this machine.
            using ServiceProvider provider = services.BuildServiceProvider();
            var host = provider.GetRequiredService<CommandHost>();
            WorkbenchKeyBinding[] declarations = [.. new TombEditorKeyContributor(() => layout).CreateKeyBindings(PrimaryModifierProfile.Windows)];
            WorkbenchKeyBindings keys = Task.Run(() => WorkbenchKeyBindings.CreateAsync(host, declarations, file, new TombEditorEditingFocus(static () => null))).GetAwaiter().GetResult();

            Assert.AreEqual(CommandHandler.Commands.Count(), keys.Descriptors.Count);
            Assert.AreEqual(0, keys.FindUnknownCommands(host.Catalog).Count, "Every key is bound to a command of the catalog.");
            Assert.AreNotEqual(string.Empty, keys.GetDisplayText("Undo"));
            Assert.AreEqual(KeyScope.Editor, keys.GetScope("Undo"));
            Assert.IsFalse(File.Exists(file), "Loading the defaults writes no file.");
        });
    }

    [TestMethod]
    public void TheRootRegistersTheKeyBindingsOfTheEditor_AndTheFactoryBuildsThem()
    {
        StaUiThread.Run(() =>
        {
            string file = Path.Combine(Path.GetTempPath(), "te-keys-" + Guid.NewGuid().ToString("N") + ".json");
            var services = new ServiceCollection();

            services.AddTombEditor(static () => null, file);

            using ServiceProvider provider = services.BuildServiceProvider();

            Assert.AreEqual(1, provider.GetServices<IKeyBindingContributor>().OfType<TombEditorKeyContributor>().Count());

            WorkbenchKeyBindings keys = Task.Run(() => provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync()).GetAwaiter().GetResult();

            Assert.AreEqual(CommandHandler.Commands.Count(), keys.Descriptors.Count);
        });
    }

    private static string GoldenFolder
        => Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "KeyBindings", "Goldens");

    private static string DescribeDeclarations(KeyboardLayout layout)
    {
        var text = new StringBuilder();

        text.Append("# The key bindings that the editor declares for the ").Append(layout).Append(" keyboard layout: command | scope | default chords. Written by the key contributor; the\n");
        text.Append("# chords equal the default hotkeys of the old table of the layout (default.").Append(layout.ToString().ToLowerInvariant()).Append(".expected.txt), and the scope is the one of the old text rule.\n");

        foreach (WorkbenchKeyBinding binding in new TombEditorKeyContributor(() => layout).CreateKeyBindings(PrimaryModifierProfile.Windows).OrderBy(static binding => binding.CommandId, StringComparer.Ordinal))
            text.Append(binding.CommandId).Append(" | ").Append(binding.Scope).Append(" | ").Append(binding.DefaultBindings.Count == 0 ? "-" : string.Join(", ", binding.DefaultBindings)).Append('\n');

        return text.ToString();
    }

    // "Ctrl+Shift+S[83]" of the expected files as the text of the chord, from the virtual key code and not from a name.
    private static string ToStrokeText(string hotkey)
    {
        Match match = HotkeyWithCode().Match(hotkey);

        Assert.IsTrue(match.Success, hotkey);

        int code = int.Parse(match.Groups["code"].Value, CultureInfo.InvariantCulture);
        string modifiers = (match.Groups["text"].Value.Contains("Ctrl+", StringComparison.Ordinal) ? "Control+" : string.Empty)
            + (match.Groups["text"].Value.Contains("Shift+", StringComparison.Ordinal) ? "Shift+" : string.Empty)
            + (match.Groups["text"].Value.Contains("Alt+", StringComparison.Ordinal) ? "Alt+" : string.Empty);

        return new KeyChord(new KeyStroke(KeyOfCode(code), ModifiersOf(modifiers), KeyStrokeKind.Character)).ToString();
    }

    private static KeyModifiers ModifiersOf(string text)
        => (text.Contains("Control", StringComparison.Ordinal) ? KeyModifiers.Control : KeyModifiers.None)
            | (text.Contains("Shift", StringComparison.Ordinal) ? KeyModifiers.Shift : KeyModifiers.None)
            | (text.Contains("Alt", StringComparison.Ordinal) ? KeyModifiers.Alt : KeyModifiers.None);

    // The independent table: virtual key codes of the Windows API to the names of the key bindings.
    private static KeyCode KeyOfCode(int code)
        => code switch
        {
            >= 0x30 and <= 0x39 => Enum.Parse<KeyCode>("D" + (code - 0x30)),
            >= 0x41 and <= 0x5A => Enum.Parse<KeyCode>(((char)code).ToString()),
            >= 0x60 and <= 0x69 => Enum.Parse<KeyCode>("NumPad" + (code - 0x60)),
            >= 0x70 and <= 0x87 => Enum.Parse<KeyCode>("F" + (code - 0x6F)),
            0x09 => KeyCode.Tab,
            0x1B => KeyCode.Escape,
            0x21 => KeyCode.PageUp,
            0x22 => KeyCode.PageDown,
            0x25 => KeyCode.Left,
            0x26 => KeyCode.Up,
            0x27 => KeyCode.Right,
            0x28 => KeyCode.Down,
            0x2E => KeyCode.Delete,
            0xBB => KeyCode.Equals,
            0xBD => KeyCode.Minus,
            0xC0 => KeyCode.Grave,
            0xDB => KeyCode.LeftBracket,
            0xDC => KeyCode.Backslash,
            0xDD => KeyCode.RightBracket,
            _ => throw new AssertFailedException("The test table has no key for the code 0x" + code.ToString("X2", CultureInfo.InvariantCulture))
        };

    [GeneratedRegex(@"^(?<text>.*)\[(?<code>\d+)\]$")]
    private static partial Regex HotkeyWithCode();
}
