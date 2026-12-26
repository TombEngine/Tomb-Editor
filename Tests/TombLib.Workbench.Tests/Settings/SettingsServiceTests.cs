using System.IO;
using System.Text.Json;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class SettingsServiceTests
{
    private static readonly SettingDescriptor<int> s_fontSize = new(
        "editor.fontSize", "Editor/Font", 14, Text("Font size"), Text("Size of the editor font."),
        SettingScopes.UserAndProject, new SettingEditorHint.Range(6, 96), static value => value is < 6 or > 96 ? "The size must be between 6 and 96." : null);

    private static readonly SettingDescriptor<bool> s_autoSave = new("documents.autoSave", "Documents", false, Text("Save automatically"), Text("Saves files."));

    private static readonly SettingDescriptor<string> s_theme = new("editor.theme", "Editor/Theme", "Dark", Text("Theme"), Text("The colour theme."), SettingScopes.UserAndProject);

    private static readonly SettingDescriptor<Mode> s_mode = new("editor.mode", "Editor", Mode.Fast, Text("Mode"), Text("The mode."));

    private string _folder = string.Empty;

    private enum Mode
    {
        Fast,
        Slow
    }

    [TestInitialize]
    public void SetUp()
        => _folder = Path.Combine(Path.GetTempPath(), "TombLibWorkbenchSettings", Path.GetRandomFileName());

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public async Task NoFile_GivesTheDefaults()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
        Assert.IsFalse(fixture.Settings.Get(s_autoSave));
        Assert.AreEqual("Dark", fixture.Settings.Get(s_theme));
        Assert.AreEqual(Mode.Fast, fixture.Settings.Get(s_mode));
        Assert.IsFalse(fixture.Settings.IsSet(s_fontSize, SettingScopes.User));
        Assert.IsFalse(File.Exists(fixture.UserFile), "Reading creates no file.");
    }

    [TestMethod]
    public async Task AValueOfTheWrongType_FallsBackToTheDefault_AndIsLoggedOnce()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": "big", "documents.autoSave": 3 }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
        Assert.IsFalse(fixture.Settings.Get(s_autoSave));

        Assert.AreEqual(2, fixture.Logger.Warnings.Count, "One warning per bad value, however often it is read: " + string.Join(" | ", fixture.Logger.Warnings));
        StringAssert.Contains(fixture.Logger.Warnings[0], "editor.fontSize");
        Assert.IsFalse(fixture.Settings.IsSet(s_fontSize, SettingScopes.User), "A value that cannot be used does not count as set.");
    }

    [TestMethod]
    public async Task AValueThatTheValidationRefuses_FallsBackToTheDefault()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 500 }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
        StringAssert.Contains(fixture.Logger.Warnings.Single(), "between 6 and 96");
    }

    [TestMethod]
    public async Task TheProjectValue_WinsOverTheUserValue_WhenTheSettingAllowsTheProjectScope()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20, "documents.autoSave": true }""");
        Fixture.WriteProject(_folder, """{ "editor.fontSize": 11, "documents.autoSave": false }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(11, fixture.Settings.Get(s_fontSize));
        Assert.IsTrue(fixture.Settings.Get(s_autoSave), "documents.autoSave is a user setting only: the project file cannot change it.");
    }

    [TestMethod]
    public async Task AnInvalidProjectValue_LetsTheUserValueApply()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20 }""");
        Fixture.WriteProject(_folder, """{ "editor.fontSize": 1000 }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(20, fixture.Settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task ChangeEvents_FireOncePerChangedId_AfterAHandEdit()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20, "editor.theme": "Light" }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        _ = fixture.Settings.Get(s_fontSize);
        _ = fixture.Settings.Get(s_theme);
        var changed = new List<string>();
        fixture.Settings.SettingChanged += (_, e) => changed.Add(e.Id);

        // Two settings change, one stays.
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 12, "editor.theme": "Light", "documents.autoSave": true }""");
        _ = fixture.Settings.Get(s_autoSave);
        await fixture.Settings.ReloadAsync();

        CollectionAssert.AreEquivalent(new[] { "editor.fontSize", "documents.autoSave" }, changed);
        Assert.AreEqual(12, fixture.Settings.Get(s_fontSize), "A hand edit is picked up on reload.");
    }

    [TestMethod]
    public async Task AReloadThatChangesNothing_RaisesNothing()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20 }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        _ = fixture.Settings.Get(s_fontSize);
        int raised = 0;
        fixture.Settings.SettingChanged += (_, _) => raised++;

        await fixture.Settings.ReloadAsync();

        Assert.AreEqual(0, raised);
    }

    [TestMethod]
    public async Task ASetterOfTheSameValue_RaisesNothing_AndOfANewValueOnce()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        _ = fixture.Settings.Get(s_fontSize);
        var changed = new List<string>();
        fixture.Settings.SettingChanged += (_, e) => changed.Add(e.Id);

        await fixture.Settings.SetAsync(s_fontSize, 14);
        await fixture.Settings.SetAsync(s_fontSize, 16);
        await fixture.Settings.SetAsync(s_fontSize, 16);

        CollectionAssert.AreEqual(new[] { "editor.fontSize" }, changed);
        Assert.AreEqual(16, fixture.Settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task APerSettingSubscription_GetsTheNewValue_UntilItIsDisposed()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        var values = new List<int>();
        IDisposable subscription = fixture.Settings.Subscribe(s_fontSize, values.Add);

        await fixture.Settings.SetAsync(s_fontSize, 18);
        await fixture.Settings.SetAsync(s_autoSave, true);
        subscription.Dispose();
        await fixture.Settings.SetAsync(s_fontSize, 19);

        CollectionAssert.AreEqual(new[] { 18 }, values);
    }

    [TestMethod]
    public async Task AWrite_CreatesTheFileWithItsVersion_KeepsUnknownKeys_AndSurvivesARestart()
    {
        Fixture.WriteUser(_folder, """{ "version": 1, "futureModule.option": { "a": [1, 2] } }""");
        using (Fixture first = await Fixture.CreateAsync(_folder))
        {
            SettingsWriteResult result = await first.Settings.SetAsync(s_fontSize, 21);

            Assert.IsTrue(result.Succeeded);
        }

        string text = File.ReadAllText(Fixture.UserFilePath(_folder));
        using JsonDocument document = JsonDocument.Parse(text);
        Assert.AreEqual(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.AreEqual(21, document.RootElement.GetProperty("editor.fontSize").GetInt32());
        Assert.AreEqual(2, document.RootElement.GetProperty("futureModule.option").GetProperty("a").GetArrayLength(), "A value that nothing declares is written back.");

        using Fixture second = await Fixture.CreateAsync(_folder);
        Assert.AreEqual(21, second.Settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task AFreshFile_CarriesItsVersionFromTheFirstWrite()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        await fixture.Settings.SetAsync(s_autoSave, true);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(fixture.UserFile));
        Assert.AreEqual(1, document.RootElement.GetProperty("version").GetInt32());
    }

    [TestMethod]
    public async Task EnumsAreWrittenAsText()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        await fixture.Settings.SetAsync(s_mode, Mode.Slow);

        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "\"Slow\"");
        Assert.AreEqual(Mode.Slow, fixture.Settings.Get(s_mode));
    }

    [TestMethod]
    public async Task AnInvalidValue_IsNotWritten()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        SettingsWriteResult result = await fixture.Settings.SetAsync(s_fontSize, 1);

        Assert.AreEqual(SettingsWriteOutcome.Invalid, result.Outcome);
        Assert.IsFalse(File.Exists(fixture.UserFile));
        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task TheScopeIsChecked()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        SettingsWriteResult notAllowed = await fixture.Settings.SetAsync(s_autoSave, true, SettingScopes.Project);
        SettingsWriteResult both = await fixture.Settings.SetAsync(s_fontSize, 12, SettingScopes.UserAndProject);
        SettingsWriteResult project = await fixture.Settings.SetAsync(s_fontSize, 12, SettingScopes.Project);

        Assert.AreEqual(SettingsWriteOutcome.ScopeNotAvailable, notAllowed.Outcome);
        Assert.AreEqual(SettingsWriteOutcome.ScopeNotAvailable, both.Outcome);
        Assert.IsTrue(project.Succeeded);
        Assert.AreEqual(12, fixture.Settings.Get(s_fontSize));
        Assert.IsTrue(File.Exists(fixture.ProjectFile));
    }

    [TestMethod]
    public async Task ABatchOfSettings_IsOneWrite_AndEachChangeIsRaisedOnce()
    {
        var writes = 0;
        var store = new WorkbenchSettingsStore(Fixture.UserFilePath(_folder), prepareWrite: _ =>
        {
            writes++;

            return Task.CompletedTask;
        });

        await store.LoadAsync();

        var settings = new SettingsService(new SettingsRegistry(), store);
        var changed = new List<string>();

        _ = settings.Get(s_autoSave);
        _ = settings.Get(s_fontSize);
        settings.SettingChanged += (_, e) => changed.Add(e.Id);

        SettingsWriteResult result = await settings.SetValuesAsync([new SettingValue(s_autoSave, true), new SettingValue(s_fontSize, 20)]);

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(1, writes, "The file is written once for the batch.");
        CollectionAssert.AreEquivalent(new[] { "documents.autoSave", "editor.fontSize" }, changed);
        Assert.IsTrue(settings.Get(s_autoSave));
        Assert.AreEqual(20, settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task ABatchWithOneBadValue_WritesNothing()
    {
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        SettingsWriteResult invalid = await fixture.Settings.SetValuesAsync([new SettingValue(s_autoSave, true), new SettingValue(s_fontSize, 1)]);
        SettingsWriteResult notAllowed = await fixture.Settings.SetValuesAsync([new SettingValue(s_fontSize, 20), new SettingValue(s_autoSave, true)], SettingScopes.Project);

        Assert.AreEqual(SettingsWriteOutcome.Invalid, invalid.Outcome);
        Assert.AreEqual(SettingsWriteOutcome.ScopeNotAvailable, notAllowed.Outcome, "The setting that has no project scope refuses the batch.");
        Assert.IsFalse(File.Exists(fixture.UserFile));
        Assert.IsFalse(File.Exists(fixture.ProjectFile));
        Assert.IsFalse(fixture.Settings.Get(s_autoSave));
        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
    }

    [TestMethod]
    public async Task WithoutAProjectStore_OnlyTheUserScopeExists()
    {
        var store = new WorkbenchSettingsStore(Fixture.UserFilePath(_folder));
        using var settings = new SettingsService(new SettingsRegistry(), store);
        await store.LoadAsync();

        SettingsWriteResult result = await settings.SetAsync(s_fontSize, 12, SettingScopes.Project);

        Assert.AreEqual(SettingsWriteOutcome.ScopeNotAvailable, result.Outcome);
        Assert.IsTrue((await settings.SetAsync(s_fontSize, 12)).Succeeded);
    }

    [TestMethod]
    public async Task ABrokenFile_IsIgnored_NeverOverwritten_AndFixedByAReload()
    {
        const string broken = """{ "editor.fontSize": 20, """;
        Fixture.WriteUser(_folder, broken);
        using Fixture fixture = await Fixture.CreateAsync(_folder);

        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize), "A file that cannot be read gives the defaults.");
        SettingsWriteResult result = await fixture.Settings.SetAsync(s_fontSize, 12);

        Assert.AreEqual(SettingsWriteOutcome.Rejected, result.Outcome);
        Assert.AreEqual(broken, File.ReadAllText(fixture.UserFile), "The broken file stays byte for byte as the user left it.");
        Assert.IsTrue(fixture.Logger.Warnings.Any(static warning => warning.Contains("ignored until it is fixed", StringComparison.Ordinal)));

        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20 }""");
        await fixture.Settings.ReloadAsync();

        Assert.AreEqual(20, fixture.Settings.Get(s_fontSize));
        Assert.IsTrue((await fixture.Settings.SetAsync(s_fontSize, 12)).Succeeded);
    }

    [TestMethod]
    public async Task ResetRemovesTheValue_SoTheNextScopeOrTheDefaultApplies()
    {
        Fixture.WriteUser(_folder, """{ "editor.fontSize": 20 }""");
        Fixture.WriteProject(_folder, """{ "editor.fontSize": 11 }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        Assert.AreEqual(11, fixture.Settings.Get(s_fontSize));

        await fixture.Settings.ResetAsync(s_fontSize, SettingScopes.Project);
        Assert.AreEqual(20, fixture.Settings.Get(s_fontSize));

        await fixture.Settings.ResetAsync(s_fontSize, SettingScopes.User);
        Assert.AreEqual(14, fixture.Settings.Get(s_fontSize));
        Assert.IsFalse(fixture.Settings.IsSet(s_fontSize, SettingScopes.User));
    }

    [TestMethod]
    public async Task APrepareStep_RunsBeforeTheWrite()
    {
        var order = new List<string>();
        var store = new WorkbenchSettingsStore(Fixture.UserFilePath(_folder), prepareWrite: _ =>
        {
            order.Add("prepare:" + File.Exists(Fixture.UserFilePath(_folder)));

            return Task.CompletedTask;
        });
        await store.LoadAsync();

        await store.SetValueAsync("a", JsonSerializer.SerializeToElement(1));

        CollectionAssert.AreEqual(new[] { "prepare:False" }, order);
        Assert.IsTrue(File.Exists(Fixture.UserFilePath(_folder)));
    }

    [TestMethod]
    public void TheRegistry_RefusesADuplicateId_AndRemovesExactlyOneBatch()
    {
        var registry = new SettingsRegistry();
        int raised = 0;
        registry.Changed += (_, _) => raised++;

        IDisposable first = registry.Register([s_fontSize, s_autoSave]);
        IDisposable second = registry.Register([s_theme]);

        Assert.ThrowsException<InvalidOperationException>(() => registry.Register([s_theme]));
        Assert.ThrowsException<InvalidOperationException>(() => registry.Register([s_mode, s_mode]));
        Assert.AreEqual(3, registry.Descriptors.Count, "A refused batch adds nothing.");
        Assert.AreSame(s_theme, registry.Find("editor.theme"));

        first.Dispose();
        first.Dispose();

        CollectionAssert.AreEqual(new[] { "editor.theme" }, registry.Descriptors.Select(static descriptor => descriptor.Id).ToArray());
        Assert.AreEqual(3, raised, "Two registrations and one removal raise one event each; the refused ones and the second dispose raise none.");

        second.Dispose();
        Assert.AreEqual(0, registry.Descriptors.Count);
    }

    [TestMethod]
    public void ADescriptor_NeedsAScopeAndAnAllowedDefault()
    {
        Assert.ThrowsException<ArgumentException>(() => new SettingDescriptor<int>("a", "A", 1, Text("t"), Text("d"), SettingScopes.None));
        Assert.ThrowsException<ArgumentException>(() => new SettingDescriptor<int>(" ", "A", 1, Text("t"), Text("d")));
        Assert.ThrowsException<ArgumentException>(() => new SettingDescriptor<int>("a", "A", 5, Text("t"), Text("d"), validate: static _ => "no"));
    }

    [TestMethod]
    public async Task ADescriptorThatTheRegistryGainsLater_IsFollowedWithoutAnEventForItsFirstValue()
    {
        Fixture.WriteUser(_folder, """{ "editor.theme": "Light" }""");
        using Fixture fixture = await Fixture.CreateAsync(_folder);
        int raised = 0;
        fixture.Settings.SettingChanged += (_, _) => raised++;

        using IDisposable registration = fixture.Registry.Register([s_theme]);
        Fixture.WriteUser(_folder, """{ "editor.theme": "Black" }""");
        await fixture.Settings.ReloadAsync();

        Assert.AreEqual(1, raised, "The theme changed after it was known.");
    }

    private static LocalizedText Text(string english)
        => new("~Test." + english, english);

    private sealed class Fixture : IDisposable
    {
        private Fixture(string folder, SettingsRegistry registry, WorkbenchSettingsStore user, WorkbenchSettingsStore project, CapturingLogger<SettingsService> logger)
        {
            Registry = registry;
            UserStore = user;
            ProjectStore = project;
            Logger = logger;
            UserFile = UserFilePath(folder);
            ProjectFile = ProjectFilePath(folder);
            Settings = new SettingsService(registry, user, project, logger);
        }

        public SettingsRegistry Registry { get; }

        public WorkbenchSettingsStore UserStore { get; }

        public WorkbenchSettingsStore ProjectStore { get; }

        public CapturingLogger<SettingsService> Logger { get; }

        public SettingsService Settings { get; }

        public string UserFile { get; }

        public string ProjectFile { get; }

        public static string UserFilePath(string folder)
            => Path.Combine(folder, "user", "settings.json");

        public static string ProjectFilePath(string folder)
            => Path.Combine(folder, "project", ".tide", "settings.json");

        public static void WriteUser(string folder, string json)
            => Write(UserFilePath(folder), json);

        public static void WriteProject(string folder, string json)
            => Write(ProjectFilePath(folder), json);

        public static async Task<Fixture> CreateAsync(string folder)
        {
            var logger = new CapturingLogger<SettingsService>();
            var registry = new SettingsRegistry();
            var user = new WorkbenchSettingsStore(UserFilePath(folder), logger: logger);
            var project = new WorkbenchSettingsStore(ProjectFilePath(folder), logger: logger);

            await user.LoadAsync();
            await project.LoadAsync();

            return new Fixture(folder, registry, user, project, logger);
        }

        public void Dispose()
            => Settings.Dispose();

        private static void Write(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }
    }
}
