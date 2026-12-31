using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using TestSupport;
using TombLib.Input;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Inputs for the migration of the hotkeys from XML to JSON: the <c>UI_Hotkeys</c> element as the Configuration serializer writes it (the default set and two
/// customized sets), each with the bindings that the existing loader must give.
/// </summary>
/// <remarks>
/// <para>
/// The files are in <c>HotkeyFixtures</c>. <c>default.xml</c> holds only <c>UseDefault</c>, which means the default of the keyboard layout of the machine that
/// loads the file (that is why there is one expected file of the default set for each layout). <c>customized.xml</c> remaps a key, removes a binding, adds a binding
/// and gives a command a second key. <c>azerty.xml</c> was written on a QWERTY machine from the AZERTY set, so it holds the layout dependent bindings as explicit keys.
/// Their expected files list the explicit entries; every other command has the default of the loading machine.
/// </para>
/// <para>
/// Set <c>TE_UPDATE_GOLDENS=1</c> on a machine with a QWERTY layout to write the fixtures again; on any other layout the run refuses, because the serializer
/// compares the set with the default of the machine and would write another file.
/// </para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class HotkeyMigrationTests
{
    /// <summary>Gets the names of the customized samples.</summary>
    public static IEnumerable<object[]> CustomizedSamples
        => [["customized"], ["azerty"]];

    [TestMethod]
    public void TheFixturesAreWhatTheSerializerWrites()
    {
        KeyboardLayout layout = KeyboardLayoutDetector.KeyboardLayout;

        if (layout != KeyboardLayout.Qwerty)
        {
            if (Golden.Updating)
                Assert.Fail($"{Golden.UpdateVariable}=1 refused: this machine has the {layout} keyboard layout, and the fixtures must be written on a QWERTY machine (the serializer writes UseDefault for what equals the default of the machine). Nothing was written.");

            Assert.Inconclusive($"The fixtures are written on a machine with a QWERTY keyboard layout; this machine has {layout}.");
        }

        foreach ((string name, (HotkeySets set, string expected)) in CreateSamples())
        {
            Check(name, ".xml", Serialize(set));

            if (expected.Length > 0)
                Check(name + ".expected", ".txt", expected);
        }

        foreach (KeyboardLayout item in Enum.GetValues<KeyboardLayout>())
            Check($"default.{item.ToString().ToLowerInvariant()}.expected", ".txt", DescribeAll(new HotkeySets(item), $"Expected bindings after loading default.xml on a machine with the {item} keyboard layout."));

        if (Golden.Updating)
            Assert.Fail($"The hotkey fixtures were written because {Golden.UpdateVariable}=1. Run the tests again without it.");
    }

    [TestMethod]
    public void TheDefaultSetLoadsAsTheDefaultOfTheKeyboardLayout()
    {
        HotkeyConfigurationXml configuration = Load("default");
        KeyboardLayout layout = KeyboardLayoutDetector.KeyboardLayout;
        Dictionary<string, string> expected = ReadExpected($"default.{layout.ToString().ToLowerInvariant()}.expected.txt");

        AssertAllBindings(configuration, expected, fallback: null);
    }

    [TestMethod]
    [DynamicData(nameof(CustomizedSamples), DynamicDataSourceType.Property)]
    public void ACustomizedSetLoadsAsTheExpectedBindings(string sample)
    {
        HotkeyConfigurationXml configuration = Load(sample);
        Dictionary<string, string> explicitBindings = ReadExpected(sample + ".expected.txt");

        Assert.IsTrue(explicitBindings.Count > 0, "The expected file of " + sample + " lists no explicit binding.");
        AssertAllBindings(configuration, explicitBindings, fallback: new HotkeySets(KeyboardLayoutDetector.KeyboardLayout));
    }

    private static void Check(string name, string extension, string text)
    {
        if (Golden.Updating)
            Golden.Write(CharacterizationPaths.HotkeyFixtures, name, text, extension);
        else
            Golden.Verify(CharacterizationPaths.HotkeyFixtures, name, text, extension);
    }

    private static Dictionary<string, (HotkeySets, string)> CreateSamples()
    {
        var samples = new Dictionary<string, (HotkeySets, string)>(StringComparer.Ordinal)
        {
            ["default"] = (new HotkeySets(KeyboardLayout.Qwerty), string.Empty)
        };

        // A remapped key (Undo), a removed binding (Redo), a second key (SaveLevel), another key for a command with a default (SwitchLightingMode),
        // and a key for a command that has none (AddItem).
        HotkeySets customized = new(KeyboardLayout.Qwerty)
        {
            ["Undo"] = [new Hotkey { Keys = EditorKey.Control | EditorKey.Shift | EditorKey.U }],
            ["Redo"] = [],
            ["SaveLevel"] = [new Hotkey { Keys = EditorKey.Control | EditorKey.S }, new Hotkey { Keys = EditorKey.F12 }],
            ["SwitchLightingMode"] = [new Hotkey { Keys = EditorKey.F9 }],
            ["AddItem"] = [new Hotkey { Keys = EditorKey.Control | EditorKey.Alt | EditorKey.I }]
        };

        samples["customized"] = (customized, DescribeExplicit(customized, "Expected bindings after loading customized.xml: the explicit entries of the file."));

        // The AZERTY set, written on a QWERTY machine, plus one remapped key.
        HotkeySets azerty = new(KeyboardLayout.Azerty)
        {
            ["ResetCamera"] = [new Hotkey { Keys = EditorKey.F10 }]
        };

        samples["azerty"] = (azerty, DescribeExplicit(azerty, "Expected bindings after loading azerty.xml: the explicit entries of the file."));

        return samples;
    }

    // The explicit entries of a file are those that differ from the default of the machine that wrote it, which is a QWERTY machine.
    private static string DescribeExplicit(HotkeySets set, string title)
    {
        var defaults = new HotkeySets(KeyboardLayout.Qwerty);
        var text = new StringBuilder("# " + title + "\n");

        text.Append("# Every command that is not listed has the default of the keyboard layout of the machine that loads the file. '-' means no binding.\n");

        foreach ((string name, SortedSet<Hotkey> hotkeys) in set.Where(pair => !pair.Value.SetEquals(defaults[pair.Key])))
            text.Append(name).Append(": ").Append(Format(hotkeys)).Append('\n');

        return text.ToString();
    }

    private static string DescribeAll(HotkeySets set, string title)
    {
        var text = new StringBuilder("# " + title + "\n");

        foreach ((string name, SortedSet<Hotkey> hotkeys) in set)
            text.Append(name).Append(": ").Append(Format(hotkeys)).Append('\n');

        return text.ToString();
    }

    /// <summary>Writes hotkeys with the names and codes of the keys, or <c>-</c> for none.</summary>
    internal static string Format(IEnumerable<Hotkey>? hotkeys)
        => hotkeys is null ? "(null)" : CommandCatalog.FormatHotkeys(hotkeys) is { Length: > 0 } text ? text : "-";

    private static string Serialize(HotkeySets set)
    {
        var configuration = new HotkeyConfigurationXml { UI_Hotkeys = set };

        using var stream = new MemoryStream();

        configuration.Save(stream);
        stream.Position = 0;

        XElement hotkeys = XDocument.Load(stream).Root?.Element("UI_Hotkeys") ?? throw new InvalidOperationException("The configuration has no UI_Hotkeys element.");
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Configuration", hotkeys));

        using var output = new MemoryStream();

        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
            document.Save(writer);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static HotkeyConfigurationXml Load(string sample)
    {
        string path = Path.Combine(CharacterizationPaths.HotkeyFixtures, sample + ".xml");

        Assert.IsTrue(File.Exists(path), "The fixture " + path + " does not exist.");

        using FileStream stream = File.OpenRead(path);

        return HotkeyConfigurationXml.Load(stream);
    }

    private static Dictionary<string, string> ReadExpected(string fileName)
    {
        string path = Path.Combine(CharacterizationPaths.HotkeyFixtures, fileName);

        Assert.IsTrue(File.Exists(path), "The fixture " + path + " does not exist.");

        return File.ReadAllLines(path)
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(": ", 2))
            .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.OrdinalIgnoreCase);
    }

    private static void AssertAllBindings(HotkeyConfigurationXml configuration, Dictionary<string, string> expected, HotkeySets? fallback)
    {
        var mismatches = new List<string>();

        foreach ((string name, SortedSet<Hotkey> hotkeys) in configuration.UI_Hotkeys)
        {
            string actual = Format(hotkeys);
            string wanted = expected.TryGetValue(name, out string? text) ? text : fallback is not null ? Format(fallback[name]) : "(not listed)";

            if (actual != wanted)
                mismatches.Add($"{name}: loaded {actual}, expected {wanted}");
        }

        Assert.AreEqual(CommandHandler.Commands.Count(), configuration.UI_Hotkeys.Count, "The loaded set does not have an entry for every command.");
        Assert.AreEqual(0, mismatches.Count, string.Join(Environment.NewLine, mismatches.Take(20)));

        foreach (string name in expected.Keys)
            Assert.IsTrue(configuration.UI_Hotkeys.Any(pair => pair.Key.Equals(name, StringComparison.OrdinalIgnoreCase)), "The expected file names the unknown command " + name + ".");
    }
}
