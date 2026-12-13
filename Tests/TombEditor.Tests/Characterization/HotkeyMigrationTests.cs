using System.IO;
using System.Text;
using System.Xml.Linq;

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
/// <para>Set <c>TE_UPDATE_GOLDENS=1</c> on a machine with a QWERTY layout to write the fixtures again.</para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class HotkeyMigrationTests
{
    private const string Qwerty = "default";

    /// <summary>Gets the names of the customized samples.</summary>
    public static IEnumerable<object[]> CustomizedSamples
        => [["customized"], ["azerty"]];

    [TestMethod]
    public void TheFixturesAreWhatTheSerializerWrites()
    {
        if (!GoldenFiles.Updating && KeyboardLayoutDetector.KeyboardLayout != KeyboardLayout.Qwerty)
            Assert.Inconclusive("The fixtures are written on a machine with a QWERTY keyboard layout; this machine has " + KeyboardLayoutDetector.KeyboardLayout + ".");

        Directory.CreateDirectory(GoldenFiles.HotkeyFixtures);

        Dictionary<string, (HotkeySets Set, string Expected)> samples = CreateSamples();

        foreach ((string name, (HotkeySets set, string expected)) in samples)
        {
            string xml = Serialize(set);

            GoldenFiles.Verify(Path.Combine(GoldenFiles.HotkeyFixtures, name + ".xml"), xml, $"The XML of the sample {name}", failWhenWritten: false);

            if (expected.Length > 0)
                GoldenFiles.Verify(Path.Combine(GoldenFiles.HotkeyFixtures, name + ".expected.txt"), expected, $"The expected bindings of the sample {name}", failWhenWritten: false);
        }

        foreach (KeyboardLayout layout in Enum.GetValues<KeyboardLayout>())
        {
            string text = DescribeAll(new HotkeySets(layout), $"Expected bindings after loading default.xml on a machine with the {layout} keyboard layout.");

            GoldenFiles.Verify(Path.Combine(GoldenFiles.HotkeyFixtures, $"default.{layout.ToString().ToLowerInvariant()}.expected.txt"), text,
                $"The expected bindings of the default set for {layout}", failWhenWritten: false);
        }

        if (GoldenFiles.Updating)
            Assert.Fail($"The hotkey fixtures were written because {GoldenFiles.UpdateVariable}=1. Run the tests again without it.");
    }

    [TestMethod]
    public void TheDefaultSetLoadsAsTheDefaultOfTheKeyboardLayout()
    {
        Configuration configuration = Load("default");
        KeyboardLayout layout = KeyboardLayoutDetector.KeyboardLayout;
        Dictionary<string, string> expected = ReadExpected($"default.{layout.ToString().ToLowerInvariant()}.expected.txt");

        AssertAllBindings(configuration, expected, fallback: null);
    }

    [TestMethod]
    [DynamicData(nameof(CustomizedSamples), DynamicDataSourceType.Property)]
    public void ACustomizedSetLoadsAsTheExpectedBindings(string sample)
    {
        Configuration configuration = Load(sample);
        Dictionary<string, string> explicitBindings = ReadExpected(sample + ".expected.txt");

        Assert.IsTrue(explicitBindings.Count > 0, "The expected file of " + sample + " lists no explicit binding.");
        AssertAllBindings(configuration, explicitBindings, fallback: new HotkeySets(KeyboardLayoutDetector.KeyboardLayout));
    }

    private static Dictionary<string, (HotkeySets Set, string Expected)> CreateSamples()
    {
        var samples = new Dictionary<string, (HotkeySets, string)>(StringComparer.Ordinal);

        samples["default"] = (new HotkeySets(KeyboardLayout.Qwerty), string.Empty);

        // A remapped key (Undo), a removed binding (Redo), a second key (SaveLevel), another key for a command with a default (SwitchLightingMode),
        // and a key for a command that has none (AddItem).
        HotkeySets customized = new(KeyboardLayout.Qwerty);

        customized["Undo"] = [new Hotkey { Keys = TombLib.Input.EditorKey.Control | TombLib.Input.EditorKey.Shift | TombLib.Input.EditorKey.U }];
        customized["Redo"] = [];
        customized["SaveLevel"] = [new Hotkey { Keys = TombLib.Input.EditorKey.Control | TombLib.Input.EditorKey.S }, new Hotkey { Keys = TombLib.Input.EditorKey.F12 }];
        customized["SwitchLightingMode"] = [new Hotkey { Keys = TombLib.Input.EditorKey.F9 }];
        customized["AddItem"] = [new Hotkey { Keys = TombLib.Input.EditorKey.Control | TombLib.Input.EditorKey.Alt | TombLib.Input.EditorKey.I }];
        samples["customized"] = (customized, DescribeExplicit(customized, "Expected bindings after loading customized.xml: the explicit entries of the file."));

        // The AZERTY set, written on a QWERTY machine, plus one remapped key.
        HotkeySets azerty = new(KeyboardLayout.Azerty);

        azerty["ResetCamera"] = [new Hotkey { Keys = TombLib.Input.EditorKey.F10 }];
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

    private static string Format(IEnumerable<Hotkey> hotkeys)
        => CommandCatalog.FormatHotkeys(hotkeys) is { Length: > 0 } text ? text : "-";

    private static string Serialize(HotkeySets set)
    {
        var configuration = new Configuration { UI_Hotkeys = set };

        using var stream = new MemoryStream();

        configuration.Save(stream);
        stream.Position = 0;

        XElement hotkeys = XDocument.Load(stream).Root!.Element("UI_Hotkeys")!;
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("Configuration", hotkeys));

        using var output = new MemoryStream();

        using (var writer = System.Xml.XmlWriter.Create(output, new System.Xml.XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
            document.Save(writer);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static Configuration Load(string sample)
    {
        string path = Path.Combine(GoldenFiles.HotkeyFixtures, sample + ".xml");

        Assert.IsTrue(File.Exists(path), "The fixture " + path + " does not exist.");

        using FileStream stream = File.OpenRead(path);

        return new Configuration().Load<Configuration>(stream);
    }

    private static Dictionary<string, string> ReadExpected(string fileName)
    {
        string path = Path.Combine(GoldenFiles.HotkeyFixtures, fileName);

        Assert.IsTrue(File.Exists(path), "The fixture " + path + " does not exist.");

        return File.ReadAllLines(path)
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split(": ", 2))
            .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.OrdinalIgnoreCase);
    }

    private static void AssertAllBindings(Configuration configuration, Dictionary<string, string> expected, HotkeySets? fallback)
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
