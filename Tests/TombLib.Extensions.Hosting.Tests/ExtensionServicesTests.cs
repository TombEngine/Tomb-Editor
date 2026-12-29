namespace TombLib.Extensions.Hosting.Tests;

/// <summary>
/// The services that an extension can ask for: its options, texts, messages and folders, and the notices of the program.
/// </summary>
[TestClass]
public sealed class ExtensionServicesTests
{
    private static readonly SwitchOption s_switch = new("switch", "Switch", Default: true);
    private static readonly NumberOption s_number = new("number", "Number", Default: 2.5, Minimum: 0, Maximum: 10) { Decimals = 1 };
    private static readonly TextOption s_text = new("text", "Text");
    private static readonly ChoiceOption s_choice = new("choice", "Choice", Default: "a", [new("a", "First"), new("b", "Second")]);
    private static readonly CheckListEntry[] s_kinds = [new("statics", "Statics"), new("sprites", "Sprites") { IsChecked = false }];
    private static readonly CheckListOption s_exported = new("exported", "Objects to export", s_kinds);

    [TestMethod]
    public void AnOptionHasItsDefault_UntilTheUserChangesIt()
    {
        using var rig = new Rig();
        IExtensionOptions options = rig.Get<IExtensionOptions>();

        Assert.AreEqual((true, 2.5, string.Empty, "a"), (options.Get(s_switch), options.Get(s_number), options.Get(s_text), options.Get(s_choice)));

        rig.Store((s_switch, false), (s_number, 7.5), (s_text, "Some text"), (s_choice, "b"));

        Assert.AreEqual((false, 7.5, "Some text", "b"), (options.Get(s_switch), options.Get(s_number), options.Get(s_text), options.Get(s_choice)));
    }

    [TestMethod]
    public void ACheckListStoresOnlyTheEntriesThatDifferFromTheirDefault()
    {
        using var rig = new Rig();
        IExtensionOptions options = rig.Get<IExtensionOptions>();

        CollectionAssert.AreEqual(new[] { "statics" }, Checked(s_kinds));

        rig.Store((s_exported, new CheckListValue(new Dictionary<string, bool> { ["statics"] = false, ["sprites"] = true })));

        Assert.AreEqual("""{"sprites":true,"statics":false}""", rig.Program.Settings.Options["Test.One/exported"]);
        CollectionAssert.AreEqual(new[] { "sprites" }, Checked(s_kinds));

        // A new version of the extension with another default leaves the choice of the user alone.
        CollectionAssert.AreEqual(Array.Empty<string>(), Checked([new("statics", "Statics") { IsChecked = false }]));

        rig.Store((s_exported, new CheckListValue(new Dictionary<string, bool>())));
        Assert.AreEqual(0, rig.Program.Settings.Options.Count, "A list with only defaults is not stored.");

        string[] Checked(CheckListEntry[] entries)
            => [.. entries.Where(options.Get(s_exported).IsChecked).Select(static entry => entry.Name)];
    }

    [TestMethod]
    public void AnExtensionHearsOnceOfTheOptionsThatChangedTogether_AndNotOfThoseOfOthers()
    {
        using var rig = new Rig();
        IExtensionOptions options = rig.Get<IExtensionOptions>();
        var heard = new List<(bool, double)>();

        options.Changed += static () => throw new InvalidOperationException("No disk.");
        options.Changed += () => heard.Add((options.Get(s_switch), options.Get(s_number)));

        rig.Store((s_switch, false), (s_number, 7.5));
        CollectionAssert.AreEqual(new[] { (false, 7.5) }, heard);
        StringAssert.Contains(rig.Program.Messages.All.Single().Text, "No disk.");

        rig.Store((s_switch, false), (s_number, 7.5));
        rig.Program.Settings.Options = ExtensionOptionValues.Write(rig.Program.Settings.Options, [("Test.One.More", s_number, 3.0), ("Test.Other", s_switch, false)]);
        Assert.AreEqual(1, heard.Count);

        // The defaults are not stored, so nothing is left for this one.
        rig.Store((s_switch, true), (s_number, 2.5));
        CollectionAssert.AreEqual(new[] { (false, 7.5), (true, 2.5) }, heard);
    }

    [TestMethod]
    [DataRow("exported", "statics")]
    [DataRow("exported", "null")]
    [DataRow("number", "11")]
    [DataRow("number", "NaN")]
    [DataRow("number", "many")]
    [DataRow("choice", "c")]
    [DataRow("switch", "perhaps")]
    public void AStoredValueThatTheOptionCannotHave_IsTheDefault(string name, string stored)
    {
        ExtensionOption option = new ExtensionOption[] { s_switch, s_number, s_choice, s_exported }.Single(option => option.Name == name);

        Assert.AreEqual(ExtensionOptionValues.GetDefault(option), ExtensionOptionValues.Read(new Dictionary<string, string> { ["Test.One/" + name] = stored }, "Test.One", option));
    }

    [TestMethod]
    public void OnlyChangedValuesAreStored_AndTheOnesOfOtherExtensionsStay()
    {
        var stored = new Dictionary<string, string> { ["Test.Other/switch"] = "False", ["Test.One/number"] = "3" };

        IReadOnlyDictionary<string, string> result = ExtensionOptionValues.Write(stored, [("Test.One", s_number, 2.5), ("Test.One", s_switch, false)]);

        CollectionAssert.AreEquivalent(new Dictionary<string, string> { ["Test.Other/switch"] = "False", ["Test.One/switch"] = "False" }, result.ToDictionary());
    }

    [TestMethod]
    [DataRow("en", "Hello", "Color")]
    [DataRow("de", "Hallo", "Color")]
    [DataRow("de-AT", "Servus", "Color")]
    [DataRow("pl", "Hello", "Color")]
    [DataRow(null, "Hello", "Color")]
    public void ATextComesFromTheClosestLanguageThatHasIt(string? language, string greeting, string color)
    {
        using var rig = new Rig(language);
        rig.AddTexts("en", """{ "hello": "Hello", "color": "Color", "count": "{0} of {1}" }""");
        rig.AddTexts("de", """{ "hello": "Hallo" }""");
        rig.AddTexts("de-at", """{ "hello": "Servus" }""");
        IExtensionTexts texts = rig.Get<IExtensionTexts>();

        Assert.AreEqual((greeting, color, "3 of 5", "other"), (texts["hello"], texts["color"], texts.Format("count", 3, 5), texts["other"]));
    }

    [TestMethod]
    public void WithoutTextFiles_ATextIsItsKey()
    {
        using var rig = new Rig("de");

        Assert.AreEqual("hello", rig.Get<IExtensionTexts>()["hello"]);
    }

    [TestMethod]
    public void ADamagedTextFile_IsNamed()
    {
        using var rig = new Rig("en");
        rig.AddTexts("en", "{ \"hello\": ");
        IExtensionTexts texts = rig.Get<IExtensionTexts>();

        StringAssert.Contains(Assert.ThrowsException<InvalidDataException>(() => texts["hello"]).Message, "Texts/en.json is damaged");
    }

    [TestMethod]
    public void TextsWithAByteOrderMark_AreRead()
    {
        using var rig = new Rig();

        rig.AddTexts("en", "\uFEFF{ \"hello\": \"Hello\" }");

        Assert.AreEqual("Hello", rig.Get<IExtensionTexts>()["hello"]);
    }

    [TestMethod]
    public void AMessageNamesTheExtension()
    {
        using var rig = new Rig();

        rig.Get<IExtensionMessages>().Show("Copied.", MessageKind.Warning);

        Assert.AreEqual(("One: Copied.", MessageKind.Warning), rig.Program.Messages.All.Single());
    }

    [TestMethod]
    public void TheDataFolderIsApartFromTheProgram_AndExistsOnceItIsAskedFor()
    {
        using var rig = new Rig();
        IExtensionFiles files = rig.Get<IExtensionFiles>();

        Assert.AreEqual(rig.Folder, files.ProgramFolder);
        Assert.AreEqual(Path.Combine(rig.Program.Environment.DataFolder, "Test.One"), files.DataFolder);
        Assert.IsTrue(Directory.Exists(files.DataFolder));
    }

    [TestMethod]
    public void EveryExtensionHearsWhenTheProgramIsReadyAndWhenItEnds_AlsoWhenOneFails()
    {
        using var rig = new Rig();
        IProgram program = rig.Get<IProgram>();
        var heard = new List<string>();

        program.Ready += static () => throw new InvalidOperationException("No disk.");
        program.Ready += () => heard.Add("ready");
        program.Ending += () => heard.Add("ending");

        rig.Program.Get<ExtensionProgram>().AnnounceReady();
        rig.Program.Get<ExtensionProgram>().AnnounceEnding();

        CollectionAssert.AreEqual(new[] { "ready", "ending" }, heard);
        Assert.AreEqual(MessageKind.Error, rig.Program.Messages.All.Single().Kind);
        StringAssert.Contains(rig.Program.Messages.All.Single().Text, "No disk.");
    }

    [TestMethod]
    public void AnExtensionGetsNoOtherService()
    {
        using var rig = new Rig();

        Assert.IsNull(rig.Services.GetService(typeof(IExtensionSettings)));
    }

    private sealed class Rig : IDisposable
    {
        public Rig(string? language = null)
        {
            Program = new(language);
            Folder = Path.Combine(Program.Extensions.Path, "One");
            Services = Program.Get<ExtensionServicesFactory>().Create(Folder, new("Test.One", "One", "1.0", "Someone", string.Empty, "One.dll"), []);
        }

        public ExtensionRig Program { get; }

        public string Folder { get; }

        public IServiceProvider Services { get; }

        public T Get<T>()
            => (T)Services.GetService(typeof(T))!;

        public void Store(params (ExtensionOption Option, object Value)[] values)
            => Program.Settings.Options = ExtensionOptionValues.Write(new Dictionary<string, string>(), values.Select(static item => ("Test.One", item.Option, item.Value)));

        public void AddTexts(string language, string content)
            => File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(Folder, "Texts")).FullName, language + ".json"), content);

        public void Dispose()
            => Program.Dispose();
    }
}
