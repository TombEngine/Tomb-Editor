using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The services that an extension can ask for: its options, texts, messages and folders, and the notice after a build.
/// </summary>
[TestClass]
public sealed class ExtensionServicesTests
{
    private static readonly SwitchOption s_switch = new("switch", "Switch", Default: true);
    private static readonly NumberOption s_number = new("number", "Number", Default: 2.5, Minimum: 0, Maximum: 10) { Decimals = 1 };
    private static readonly TextOption s_text = new("text", "Text");
    private static readonly ChoiceOption s_choice = new("choice", "Choice", Default: "a", [new("a", "First"), new("b", "Second")]);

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
    [DataRow("number", "11")]
    [DataRow("number", "NaN")]
    [DataRow("number", "many")]
    [DataRow("choice", "c")]
    [DataRow("switch", "perhaps")]
    public void AStoredValueThatTheOptionCannotHave_IsTheDefault(string name, string stored)
    {
        ExtensionOption option = new ExtensionOption[] { s_switch, s_number, s_choice }.Single(option => option.Name == name);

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
    public void AMessageNamesTheExtension()
    {
        using var rig = new Rig();

        rig.Get<IExtensionMessages>().Show("Copied.", MessageKind.Warning);

        Assert.AreEqual((PopupType.Warning, "One: Copied."), rig.Notifications.All.Single());
    }

    [TestMethod]
    public void TheDataFolderIsApartFromTheProgram_AndExistsOnceItIsAskedFor()
    {
        using var rig = new Rig();
        IExtensionFiles files = rig.Get<IExtensionFiles>();

        Assert.AreEqual(rig.Folder, files.ProgramFolder);
        Assert.AreEqual(Path.Combine(rig.Data, "Test.One"), files.DataFolder);
        Assert.IsTrue(Directory.Exists(files.DataFolder));
    }

    [TestMethod]
    public void EveryExtensionHearsOfABuild_AlsoWhenOneFails()
    {
        using var rig = new Rig();
        var level = new BuiltLevel("Level.ten", IsPreview: false);
        BuiltLevel? heard = null;

        rig.Get<ILevelBuilds>().Finished += static _ => throw new InvalidOperationException("No disk.");
        rig.Get<ILevelBuilds>().Finished += built => heard = built;

        rig.Builds.AnnounceFinished(level);

        Assert.AreSame(level, heard);
        Assert.AreEqual(PopupType.Error, rig.Notifications.All.Single().Type);
        StringAssert.Contains(rig.Notifications.All.Single().Text, "No disk.");
    }

    [TestMethod]
    public void AnExtensionGetsNoOtherService()
    {
        using var rig = new Rig();

        Assert.IsNull(rig.Services.GetService(typeof(ISettings)));
    }

    private sealed class NoLevel : IOpenLevel
    {
        public string? FileName => null;
    }

    private sealed class Rig : IDisposable
    {
        private readonly TombEditorSettingsHost _settings = TombEditorSettingsHost.CreateInMemory();
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("TombEditorExtensions");

        public Rig(string? language = null)
        {
            Folder = Path.Combine(_root.FullName, "One");
            Data = Path.Combine(_root.FullName, "Data");
            Builds = new(Notifications);
            Services = new ExtensionServicesFactory(new NoLevel(), new NoHistory(), Builds, new CommandStateRequests(), Notifications, _settings.Settings, new(_root.FullName, Data, () => language))
                .Create(Folder, new("Test.One", "One", "1.0", "Someone", string.Empty, "One.dll"));
        }

        public string Folder { get; }

        public string Data { get; }

        public RecordedNotifications Notifications { get; } = new();

        public LevelBuilds Builds { get; }

        public IServiceProvider Services { get; }

        public T Get<T>()
            => (T)Services.GetService(typeof(T))!;

        public void Store(params (ExtensionOption Option, object Value)[] values)
            => _settings.Settings.SetAsync(ExtensionSettings.Options, ExtensionOptionValues.Write(new Dictionary<string, string>(), values.Select(static item => ("Test.One", item.Option, item.Value)))).Wait();

        public void AddTexts(string language, string content)
            => File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(Folder, "Texts")).FullName, language + ".json"), content);

        public void Dispose()
        {
            _settings.Dispose();
            _root.Delete(recursive: true);
        }
    }
}
