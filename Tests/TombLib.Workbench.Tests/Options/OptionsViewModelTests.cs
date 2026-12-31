using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services;

namespace TombLib.Workbench.Tests.Options;

/// <summary>
/// The model of the Options window: what is generated from a descriptor, the search, the modified marker, the reset, Apply and Cancel, the two scopes and
/// the pages that follow the values.
/// </summary>
[TestClass]
public class OptionsViewModelTests
{
    private static readonly SettingDescriptor<bool> s_wrap = new("editor.wordWrap", "Editor/View", false, new("~T.wrap.Title", "Word wrap"), new("~T.wrap.Description", "Continues a long line on the next row."), SettingScopes.UserAndProject);

    private static readonly SettingDescriptor<int> s_undo = new(
        "editor.undoStackSize", "Editor/Typing", 256, new("~T.undo.Title", "Undo steps"), new("~T.undo.Description", "How many steps."), SettingScopes.User,
        new SettingEditorHint.Range(16, 1024, 16), static value => value is < 16 or > 1024 ? "Between 16 and 1,024." : null);

    private static readonly SettingDescriptor<string> s_family = new("editor.fontFamily", "Editor/Font", "Consolas", new("~T.font.Title", "Font family"), new("~T.font.Description", "The font."), SettingScopes.UserAndProject, new SettingEditorHint.Font());

    private static readonly SettingDescriptor<bool> s_autoSave = new("documents.autoSave", "Documents", false, new("~T.save.Title", "Save files automatically"), new("~T.save.Description", "Saves a changed file shortly after you stop typing."));

    private static readonly SettingDescriptor<bool> s_oldCompiler = new("irisScript.build.useNgCenter", "IrisScript", false, new("~T.old.Title", "Build with the old compiler"), new("~T.old.Description", "Temporary."), SettingScopes.UserAndProject);

    private static readonly SettingDescriptor<bool> s_include = new("irisScript.build.useNewIncludeMethod", "IrisScript", false, new("~T.inc.Title", "New include method"), new("~T.inc.Description", "Only with the old compiler."), SettingScopes.UserAndProject);

    private static readonly SettingDescriptor<bool> s_lua = new("lua.server.enabled", "Lua", true, new("~T.lua.Title", "Lua server"), new("~T.lua.Description", "Use the language server."));

    private string _folder = string.Empty;

    [TestInitialize]
    public void SetUp()
        => _folder = Path.Combine(Path.GetTempPath(), "TombLibWorkbenchOptions", Path.GetRandomFileName());

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void EveryDescriptor_AppearsOnItsPage_InItsGroup_WithTheRightControl() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        CollectionAssert.AreEqual(new[] { "Documents", "Editor", "IrisScript", "Lua" }, model.Pages.Select(static page => page.Id).ToArray(), string.Join("|", model.Pages.Select(static page => page.Id)));

        OptionsPageViewModel editor = model.Pages.Single(static page => page.Id == "Editor");

        CollectionAssert.AreEqual(new[] { "Font", "Typing", "View" }, editor.Groups.Select(static group => group.Header).Order().ToArray(), "The rest of the category is the group: " + string.Join("|", editor.Groups.Select(static group => group.Header)));
        Assert.AreEqual(OptionKind.Toggle, model.FindItem("editor.wordWrap")!.Kind);
        Assert.AreEqual(OptionKind.Number, model.FindItem("editor.undoStackSize")!.Kind);
        Assert.AreEqual(OptionKind.Font, model.FindItem("editor.fontFamily")!.Kind);
        Assert.AreEqual(16.0, model.FindItem("editor.undoStackSize")!.Minimum);
        Assert.AreEqual(1024.0, model.FindItem("editor.undoStackSize")!.Maximum);
        Assert.AreEqual(string.Empty, model.Pages.Single(static page => page.Id == "Documents").Groups[0].Header, "A category without a slash has no box.");
    });

    [TestMethod]
    public void AListSetting_ShowsTheLabelOfEachValue_AndStoresTheValue() => WpfTestHost.Run(() =>
    {
        SettingDescriptor<string> size = new(
            "editor.minimap.size",
            "Editor/Minimap",
            "proportional",
            new("~T.size.Title", "Size"),
            new("~T.size.Description", "How much of its height."),
            SettingScopes.UserAndProject,
            new SettingEditorHint.Choice(["proportional", "fill"], [new("~T.size.Choice.proportional", "Proportional"), new("~T.size.Choice.fill", "Fill")]));

        SettingDescriptor<string> plain = new(
            "editor.minimap.slider", "Editor/Minimap", "always", new("~T.slider.Title", "Slider"), new("~T.slider.Description", "When."), SettingScopes.UserAndProject, new SettingEditorHint.Choice(["always", "never"]));

        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder, size, plain));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel item = model.FindItem("editor.minimap.size")!;

        Assert.AreEqual(OptionKind.Choice, item.Kind);
        CollectionAssert.AreEqual(new[] { "Proportional", "Fill" }, item.ChoiceItems.Select(static choice => choice.Label).ToArray());
        CollectionAssert.AreEqual(new[] { "proportional", "fill" }, item.ChoiceItems.Select(static choice => choice.Value).ToArray());
        CollectionAssert.AreEqual(new[] { "always", "never" }, model.FindItem("editor.minimap.slider")!.ChoiceItems.Select(static choice => choice.Label).ToArray(), "A list without labels shows its values.");

        item.TextValue = "fill";

        Assert.AreEqual("fill", item.Value, "The draft holds the stored value, not the label.");
    });

    [TestMethod]
    public void TheFontList_ShowsTheStoredFont_EvenWhenItIsNotInstalled() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.fontFamily": "Not An Installed Font 123" }""");

        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel font = model.FindItem("editor.fontFamily")!;

        Assert.AreEqual("Not An Installed Font 123", font.TextValue);
        Assert.AreEqual("Not An Installed Font 123", font.FontChoices[0], "The control selects the item that equals the value, so the value must be in the list.");
        Assert.AreEqual(model.InstalledFonts.Count + 1, font.FontChoices.Count);
    });

    [TestMethod]
    public void TheFontList_FollowsASwitchOfTheScope_AndAStoredNameThatDiffersInCase() => WpfTestHost.Run(() =>
    {
        // The list is built again when the value that the control shows changes.
        string project = Path.Combine(_folder, "project", ".tide", "settings.json");

        Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        File.WriteAllText(project, """{ "editor.fontFamily": "Fira Code Not Installed 1" }""");
        Fixture.WriteUser(_folder, """{ "editor.fontFamily": "consolas" }""");

        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel font = model.FindItem("editor.fontFamily")!;

        CollectionAssert.Contains(font.FontChoices.ToArray(), "consolas", "A name that differs in case is listed, because the selection matches exactly.");

        model.IsProjectScope = true;

        CollectionAssert.Contains(font.FontChoices.ToArray(), "Fira Code Not Installed 1", "The value of the project is listed after the switch.");
    });

    [TestMethod]
    public void TheSearch_FindsASettingByTitle_Description_AndId_AndKeepsOnlyTheirPages() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        model.SearchText = "wrap";
        CollectionAssert.AreEqual(new[] { "Editor" }, model.Pages.Select(static page => page.Id).ToArray(), "By title: " + string.Join("|", model.Pages.Select(static page => page.Id)) + " / " + string.Join("|", model.AllPages.SelectMany(static page => page.Items).Select(static item => item.Title + "=" + item.IsVisible)));
        Assert.IsTrue(model.FindItem("editor.wordWrap")!.IsVisible);
        Assert.IsFalse(model.FindItem("editor.undoStackSize")!.IsVisible);

        model.SearchText = "stop typing";
        CollectionAssert.AreEqual(new[] { "Documents" }, model.Pages.Select(static page => page.Id).ToArray(), "By description.");

        model.SearchText = "useNgCenter";
        CollectionAssert.AreEqual(new[] { "IrisScript" }, model.Pages.Select(static page => page.Id).ToArray(), "By id.");

        model.SearchText = "nothing like this";
        Assert.IsTrue(model.HasNoResults);

        model.SearchText = string.Empty;
        Assert.AreEqual(4, model.Pages.Count);
    });

    [TestMethod]
    public void TheChosenPage_IsShownAgainAfterASearchThatHidIt() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out _);

        try
        {
            model.SelectedPage = model.Pages.Single(static page => page.Id == "IrisScript");
            model.SearchText = "wrap";
            Assert.AreEqual("Editor", model.SelectedPage?.Id, "A search shows its first match.");

            model.SearchText = "no page has this";
            Assert.IsNull(model.SelectedPage);

            model.SearchText = string.Empty;
            Assert.AreEqual("IrisScript", model.SelectedPage?.Id);

            // A page that is chosen among the matches is the chosen one from then on.
            model.SearchText = "e";
            model.SelectedPage = model.Pages.Single(static page => page.Id == "Lua");
            model.SearchText = string.Empty;
            WpfTestHost.Flush();
            Assert.AreEqual("Lua", model.SelectedPage?.Id);
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void AChange_IsADraft_UntilApply_AndMarksTheSetting() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;

        Assert.IsFalse(wrap.IsModified);
        Assert.IsFalse(model.HasChanges);

        wrap.ToggleValue = true;

        Assert.IsTrue(wrap.IsModified);
        Assert.IsTrue(model.HasChanges);
        Assert.IsFalse(fixture.Settings.Get(s_wrap), "Nothing reaches the settings before Apply.");
        Assert.AreEqual(true, model.GetEffectiveValue(s_wrap), "The preview reads the draft.");
        StringAssert.Contains(wrap.DefaultText, "Default: off");

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));

        Assert.IsTrue(fixture.Settings.Get(s_wrap));
        Assert.IsFalse(model.HasChanges);
        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "\"editor.wordWrap\": true");
    });

    [TestMethod]
    public void Apply_WritesEachChangeOnce_AndAValueThatWentBackToTheDefaultLeavesTheFile() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        var raised = new List<string>();

        fixture.Settings.SettingChanged += (_, e) => raised.Add(e.Id);

        model.FindItem("editor.wordWrap")!.ToggleValue = true;
        model.FindItem("editor.wordWrap")!.ToggleValue = false;
        model.FindItem("editor.undoStackSize")!.NumberValue = 128;
        model.FindItem("editor.undoStackSize")!.NumberValue = 512;

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));

        string json = File.ReadAllText(fixture.UserFile);

        Assert.IsFalse(json.Contains("wordWrap", StringComparison.Ordinal), "A setting at its default is not written: the file keeps only what the user chose.");
        StringAssert.Contains(json, "\"editor.undoStackSize\": 512");
        Assert.AreEqual(1, raised.Count(static id => id == "editor.undoStackSize"), "One write for the setting, whatever the drafts were on the way.");
    });

    [TestMethod]
    public void AStoredValueThatEqualsTheDefault_IsNotMarked_AndHasNoResetButton() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": false, "editor.undoStackSize": 256, "editor.fontFamily": "Consolas" }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        foreach (string id in new[] { "editor.wordWrap", "editor.undoStackSize", "editor.fontFamily" })
        {
            OptionItemViewModel item = model.FindItem(id)!;

            Assert.IsTrue(fixture.Settings.IsSet(item.Descriptor, SettingScopes.User), id + " is in the file.");
            Assert.IsFalse(item.IsModified, id + " equals its default, so it is not a change, whatever the file holds.");
            Assert.IsFalse(item.ResetCommand.CanExecute(null), id + " has nothing to reset.");
        }

        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true }""");

        WpfTestHost.Await(fixture.Settings.ReloadAsync());

        Assert.IsTrue(model.FindItem("editor.wordWrap")!.IsModified, "A value that differs from the default is marked.");
    });

    [TestMethod]
    public void AChangeMadeElsewhere_AndMadeBack_ClearsTheMarkerWhileTheWindowIsOpen() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;
        var changed = new List<string?>();

        wrap.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        // The View menu writes the value, on and then off; the second write leaves the key in the file with the default as its value.
        _ = WpfTestHost.Await(fixture.Settings.SetAsync(s_wrap, true));

        Assert.IsTrue(wrap.IsModified);
        Assert.IsTrue(wrap.ToggleValue);
        Assert.IsTrue(wrap.ResetCommand.CanExecute(null));

        _ = WpfTestHost.Await(fixture.Settings.SetAsync(s_wrap, false));

        Assert.IsTrue(fixture.Settings.IsSet(s_wrap, SettingScopes.User), "The key stays in the file.");
        Assert.IsFalse(wrap.ToggleValue);
        Assert.IsFalse(wrap.IsModified, "The marker follows the value, not the key.");
        Assert.IsFalse(wrap.ResetCommand.CanExecute(null));
        Assert.IsTrue(changed.Contains(nameof(OptionItemViewModel.IsModified)), "The row was told to read the marker again.");
    });

    [TestMethod]
    public void ResetOnAChangedValue_ClearsTheMarkerAndTheResetButton() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.undoStackSize": 64 }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel undo = model.FindItem("editor.undoStackSize")!;

        Assert.IsTrue(undo.IsModified);
        Assert.IsTrue(undo.ResetCommand.CanExecute(null));

        undo.ResetCommand.Execute(null);

        Assert.IsFalse(undo.IsModified);
        Assert.IsFalse(undo.ResetCommand.CanExecute(null));
        Assert.AreEqual(256, (int)undo.NumberValue);

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));

        Assert.IsFalse(File.ReadAllText(fixture.UserFile).Contains("undoStackSize", StringComparison.Ordinal), "Apply takes the entry out of the file.");
        Assert.IsFalse(undo.IsModified);
    });

    [TestMethod]
    public void AnEntryInTheProjectFile_IsAChangeOfTheProject_EvenWhenItEqualsWhatTheUserHas() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        _ = WpfTestHost.Await(fixture.Settings.SetAsync(s_wrap, false, SettingScopes.Project));

        OptionsViewModel model = fixture.CreateModel();

        model.IsProjectScope = true;

        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;

        Assert.IsTrue(wrap.IsModified, "The project pins the value: a later change of the user value does not move it.");
        Assert.IsTrue(wrap.ResetCommand.CanExecute(null), "Reset takes the pin out.");
    });

    [TestMethod]
    public void Cancel_DropsTheDrafts_AndWritesNothing() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        var closed = 0;

        model.CloseRequested += (_, _) => closed++;
        model.FindItem("editor.wordWrap")!.ToggleValue = true;

        model.Cancel();

        Assert.AreEqual(1, closed);
        Assert.IsFalse(model.HasChanges);
        Assert.IsFalse(model.FindItem("editor.wordWrap")!.ToggleValue);
        Assert.IsFalse(File.Exists(fixture.UserFile), "Cancel leaves the files alone.");
    });

    [TestMethod]
    public void ResetASetting_AndAPage_PutTheDefaultBack_AndApplyRemovesTheEntries() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64, "documents.autoSave": true }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;

        Assert.IsTrue(wrap.IsModified, "A value in the file marks the setting.");
        Assert.IsTrue(wrap.ToggleValue);

        wrap.ResetCommand.Execute(null);

        Assert.IsFalse(wrap.ToggleValue);
        Assert.IsFalse(wrap.IsModified);

        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));

        Assert.AreEqual(256, (int)model.FindItem("editor.undoStackSize")!.NumberValue);
        Assert.IsTrue(model.FindItem("documents.autoSave")!.ToggleValue, "Another page keeps its values.");
        Assert.IsFalse(File.ReadAllText(fixture.UserFile).Contains("undoStackSize", StringComparison.Ordinal), "The page was reset in the file at once, not staged.");

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));

        string json = File.ReadAllText(fixture.UserFile);

        Assert.IsFalse(json.Contains("wordWrap", StringComparison.Ordinal) || json.Contains("undoStackSize", StringComparison.Ordinal));
        StringAssert.Contains(json, "documents.autoSave");
    });

    [TestMethod]
    public void ResetToDefaults_AsksFirst_AndANoLeavesTheFileAndTheDraftsAlone() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64, "documents.autoSave": true }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        var asked = new List<string>();
        bool answer = false;
        OptionsViewModel model = fixture.CreateModel(new OptionsViewModelOptions { ConfirmReset = title => { asked.Add(title); return Task.FromResult(answer); } });

        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");
        model.FindItem("editor.undoStackSize")!.NumberValue = 99;

        Assert.IsFalse(WpfTestHost.Await(model.ResetPageAsync()));
        CollectionAssert.AreEqual(new[] { "Editor" }, asked, "The question names the page.");
        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "editor.wordWrap");
        Assert.AreEqual(99, (int)model.FindItem("editor.undoStackSize")!.NumberValue, "No: the draft stays.");

        answer = true;

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));
        Assert.AreEqual(2, asked.Count);
        Assert.AreEqual(256, (int)model.FindItem("editor.undoStackSize")!.NumberValue, "Yes: the draft goes with the values.");
        Assert.IsFalse(model.HasChanges);
        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "documents.autoSave");
        Assert.IsFalse(File.ReadAllText(fixture.UserFile).Contains("editor.", StringComparison.Ordinal), "Every setting of the page left the file.");
    });

    [TestMethod]
    public void ResetToDefaults_WritesTheFileOnce_ForTheWholePage() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64, "editor.fontFamily": "Arial", "documents.autoSave": true }""");

        var registry = new SettingsRegistry();

        _ = registry.Register([s_wrap, s_undo, s_family, s_autoSave]);

        var user = new CountingStore(new WorkbenchSettingsStore(Path.Combine(_folder, "user", "settings.json")));

        WpfTestHost.Await(user.LoadAsync());

        using var settings = new SettingsService(registry, user);
        var model = new OptionsViewModel(registry, settings, new LocalizationService());

        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

        int changes = 0;

        settings.SettingChanged += (_, _) => changes++;

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));
        Assert.AreEqual(1, user.Writes, "Three settings of the page left the file in one write.");
        Assert.AreEqual(3, changes, "Each setting that changed is announced once.");
        model.Dispose();
    });

    [TestMethod]
    public void ResetToDefaults_InTheProjectScope_RemovesTheProjectValuesOfThePageOnly_AndTheUserValuesStay() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64 }""");

        string project = Path.Combine(_folder, "project", ".tide", "settings.json");

        Directory.CreateDirectory(Path.GetDirectoryName(project) ?? string.Empty);
        File.WriteAllText(project, """{ "editor.wordWrap": false, "editor.fontFamily": "Arial", "irisScript.build.useNgCenter": true }""");

        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        model.IsProjectScope = true;
        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));

        string projectJson = File.ReadAllText(project);

        Assert.IsFalse(projectJson.Contains("editor.", StringComparison.Ordinal), "The project values of the page are gone.");
        StringAssert.Contains(projectJson, "irisScript.build.useNgCenter");
        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "editor.wordWrap");
        Assert.IsTrue(model.FindItem("editor.wordWrap")!.ToggleValue, "The page inherits the value of the user again.");
    });

    [TestMethod]
    public void ResetToDefaults_LeavesWhatThePageDoesNotShow_AndWhatACustomPageOwns() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64, "editor.fontFamily": "Arial", "irisScript.build.useNgCenter": true, "irisScript.build.useNewIncludeMethod": true }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel(new OptionsViewModelOptions
        {
            ConfirmReset = static _ => Task.FromResult(true),
            CustomPages = [new OwnerPage("Fonts", [s_family.Id])],
            GetAvailability = static (descriptor, _) => descriptor.Id == s_oldCompiler.Id ? new OptionAvailability { IsApplicable = false } : OptionAvailability.Available
        });

        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));

        string json = File.ReadAllText(fixture.UserFile);

        Assert.IsFalse(json.Contains("wordWrap", StringComparison.Ordinal) || json.Contains("undoStackSize", StringComparison.Ordinal), "What the page shows is reset.");
        StringAssert.Contains(json, "editor.fontFamily", "A setting that a custom page owns is reset by that page, not by this one.");
        Assert.AreEqual("Arial", fixture.Settings.Get(s_family));

        // The user-wide settings that the project does not use are hidden on the page, so the reset of the page leaves them (they are the user's choice for every other project).
        model.SelectedPage = model.Pages.Single(static page => page.Id == "IrisScript");
        Assert.IsFalse(model.FindItem("irisScript.build.useNgCenter")!.IsVisible, "The setting is hidden.");

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));
        Assert.IsTrue(fixture.Settings.Get(s_oldCompiler), "A setting that does not apply here survives the reset of its page.");
        Assert.IsFalse(fixture.Settings.Get(s_include), "What the page shows is reset.");
    });

    [TestMethod]
    public void ResetToDefaults_OfARefusedBatch_ShowsAMessage_LogsIt_AndKeepsTheStagedEdits() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 64 }""");

        var registry = new SettingsRegistry();

        _ = registry.Register([s_wrap, s_undo, s_family, s_autoSave]);

        var user = new CountingStore(new WorkbenchSettingsStore(Path.Combine(_folder, "user", "settings.json")));

        WpfTestHost.Await(user.LoadAsync());

        using var settings = new SettingsService(registry, user);
        var logger = new CapturingLogger<OptionsViewModel>();
        var model = new OptionsViewModel(registry, settings, new LocalizationService(), new OptionsViewModelOptions { ConfirmReset = static _ => Task.FromResult(true) }, logger);

        model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");
        model.FindItem("editor.fontFamily")!.TextValue = "Courier New";

        // A store that refuses the batch by an exception, as the one of the studio does for a batch that names two files.
        user.ThrowOnBatch = new ArgumentException("The batch names the account file and the installation file.", "values");

        Assert.IsFalse(WpfTestHost.Await(model.ResetPageAsync()), "The exception does not reach the caller.");
        StringAssert.Contains(model.Status, "The batch names the account file and the installation file.");
        Assert.IsFalse(model.Status.Contains("Parameter", StringComparison.Ordinal), "Only the sentence of the reason is shown.");
        Assert.AreEqual("Courier New", model.FindItem("editor.fontFamily")!.TextValue, "The draft was not dropped, because the write did not happen.");
        Assert.IsTrue(model.HasChanges);
        StringAssert.Contains(File.ReadAllText(user.FilePath), "editor.wordWrap");
        Assert.IsTrue(logger.Warnings.Any(static text => text.Contains("refused as one batch", StringComparison.Ordinal)), "The refusal is logged.");

        // A result that says failed (a read-only folder) keeps the drafts too.
        user.ThrowOnBatch = null;
        user.RefuseBatch = new SettingsWriteResult(SettingsWriteOutcome.Failed, "The file is read-only.");

        Assert.IsFalse(WpfTestHost.Await(model.ResetPageAsync()));
        StringAssert.Contains(model.Status, "The file is read-only.");
        Assert.AreEqual("Courier New", model.FindItem("editor.fontFamily")!.TextValue);

        // Once the write works, the page is reset and the drafts go.
        user.RefuseBatch = null;

        Assert.IsTrue(WpfTestHost.Await(model.ResetPageAsync()));
        Assert.AreEqual("Consolas", model.FindItem("editor.fontFamily")!.TextValue);
        Assert.IsFalse(model.HasChanges);
        model.Dispose();
    });

    [TestMethod]
    public void ResetToDefaults_IsAvailableForAPageWithSettings_AndNotForOneWithNone() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        model.SelectedPage = model.Pages.First();

        Assert.IsTrue(model.ResetPageCommand.CanExecute(null));

        model.SelectedPage = null;

        Assert.IsFalse(model.ResetPageCommand.CanExecute(null));
        Assert.IsFalse(WpfTestHost.Await(model.ResetPageAsync()));
    });

    [TestMethod]
    public void ARefusedValue_ShowsItsReason_AndApplyKeepsTheDraftAndSaysWhy() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel undo = model.FindItem("editor.undoStackSize")!;

        undo.NumberValue = 5000;

        Assert.IsTrue(undo.HasError);
        StringAssert.Contains(undo.Error, "1,024");

        Assert.IsFalse(WpfTestHost.Await(model.ApplyAsync()));
        StringAssert.Contains(model.Status, "1,024");
        Assert.IsTrue(model.HasChanges, "The draft stays so the user can fix it.");
        Assert.IsFalse(File.Exists(fixture.UserFile));
    });

    [TestMethod]
    public void AHandEditOfTheFile_ShowsInTheWindow_ForSettingsWithoutADraft() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;
        OptionItemViewModel undo = model.FindItem("editor.undoStackSize")!;

        undo.NumberValue = 100;

        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true, "editor.undoStackSize": 999 }""");
        WpfTestHost.Await(fixture.Settings.ReloadAsync());
        WpfTestHost.WaitUntil(() => wrap.ToggleValue, "the hand edit shows in the window");

        Assert.IsTrue(wrap.IsModified);
        Assert.AreEqual(100, (int)undo.NumberValue, "A setting with a draft keeps what the user typed.");
    });

    [TestMethod]
    public void TheProjectScope_ListsOnlySettingsThatAllowIt_WritesTheProjectFile_AndInheritsTheUserValue() => WpfTestHost.Run(() =>
    {
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        Assert.IsTrue(model.HasProjectScope);

        model.IsProjectScope = true;

        Assert.IsFalse(model.FindItem("editor.undoStackSize")!.IsVisible, "The undo size is the user's only.");
        Assert.IsTrue(model.FindItem("editor.wordWrap")!.IsVisible);
        Assert.IsTrue(model.FindItem("editor.wordWrap")!.ToggleValue, "The project inherits the value of the user.");
        Assert.IsFalse(model.FindItem("editor.wordWrap")!.IsModified, "Inherited is not modified.");
        StringAssert.Contains(model.FindItem("editor.wordWrap")!.DefaultText, "Your value: on");

        model.FindItem("editor.wordWrap")!.ToggleValue = false;

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));

        StringAssert.Contains(File.ReadAllText(fixture.ProjectFile), "\"editor.wordWrap\": false");
        StringAssert.Contains(File.ReadAllText(fixture.UserFile), "\"editor.wordWrap\": true");
        Assert.IsFalse(fixture.Settings.Get(s_wrap), "The project overrides the user.");

        model.FindItem("editor.wordWrap")!.ResetCommand.Execute(null);

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));
        Assert.IsTrue(fixture.Settings.Get(s_wrap), "Resetting the project value gives the user's back.");
    });

    [TestMethod]
    public void TheProjectScope_CanStoreAValueThatEqualsTheValueOfTheUser() => WpfTestHost.Run(() =>
    {
        // A project file that holds the value is what shares it with the team, so it is written whatever the user has.
        Fixture.WriteUser(_folder, """{ "editor.wordWrap": true }""");
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();

        model.IsProjectScope = true;

        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;

        wrap.ToggleValue = false;
        wrap.ToggleValue = true;

        Assert.IsTrue(wrap.IsModified, "The value is staged for the project file.");
        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));
        StringAssert.Contains(File.ReadAllText(fixture.ProjectFile), "\"editor.wordWrap\": true");

        wrap.ResetCommand.Execute(null);

        Assert.IsTrue(WpfTestHost.Await(model.ApplyAsync()));
        Assert.IsFalse(File.ReadAllText(fixture.ProjectFile).Contains("editor.wordWrap", StringComparison.Ordinal), "A reset removes the entry.");
    });

    [TestMethod]
    public void TheUserScope_SaysThatTheProjectFileOverridesTheSetting() => WpfTestHost.Run(() =>
    {
        // The project file beats the user file, so the user is told which value is in force.
        string project = Path.Combine(_folder, "project", ".tide", "settings.json");

        Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        File.WriteAllText(project, """{ "editor.wordWrap": true }""");

        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionItemViewModel wrap = model.FindItem("editor.wordWrap")!;
        OptionItemViewModel undo = model.FindItem("editor.undoStackSize")!;

        StringAssert.Contains(wrap.DefaultText, "This project sets on", "The user scope names the value of the project.");
        Assert.IsFalse(undo.DefaultText.Contains("This project", StringComparison.Ordinal), "A setting that the project does not set says nothing.");
    });

    [TestMethod]
    public void APageOfALanguageThatTheWorkspaceDoesNotUse_IsNotListed() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel(new OptionsViewModelOptions { IsPageAvailable = static page => page != "Lua" });

        CollectionAssert.DoesNotContain(model.Pages.Select(static page => page.Id).ToArray(), "Lua");
        Assert.IsNull(model.FindItem("lua.server.enabled"));
    });

    [TestMethod]
    public void ASwitchThatDependsOnAnother_FollowsItsDraft_AndAnUnrelatedOneIsHidden() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel(new OptionsViewModelOptions
        {
            GetAvailability = static (descriptor, read) => descriptor.Id switch
            {
                "irisScript.build.useNewIncludeMethod" => read(s_oldCompiler) is true ? OptionAvailability.Available : new OptionAvailability { IsEnabled = false, Note = "Only with the old compiler." },
                "lua.server.enabled" => new OptionAvailability { IsApplicable = false },
                _ => OptionAvailability.Available
            }
        });

        OptionItemViewModel include = model.FindItem("irisScript.build.useNewIncludeMethod")!;

        Assert.IsFalse(include.IsEnabled);
        Assert.AreEqual("Only with the old compiler.", include.Note);
        Assert.IsFalse(model.FindItem("lua.server.enabled")!.IsVisible);
        CollectionAssert.DoesNotContain(model.Pages.Select(static page => page.Id).ToArray(), "Lua", "A page with no applicable setting is not listed.");

        model.FindItem("irisScript.build.useNgCenter")!.ToggleValue = true;

        Assert.IsTrue(include.IsEnabled, "The draft of the compiler switch enables it at once.");
        Assert.AreEqual(string.Empty, include.Note);
    });

    [TestMethod]
    public void TheWindow_ShowsThePagesAndTheControlsOfTheModel_AndRemembersItsSize()
    {
        WpfTestHost.Run(() =>
        {
            using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

            OptionsViewModel model = fixture.CreateModel();
            Size? saved = null;
            var window = new OptionsWindow(model, new Size(900, 640), size => saved = size) { ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -3000, Top = 0 };

            window.Show();
            window.UpdateLayout();
            WpfTestHost.Flush();

            Assert.AreEqual("Options", window.Title);
            Assert.AreEqual(900.0, window.Width);

            model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");
            window.UpdateLayout();
            WpfTestHost.Flush();

            string[] boxes = [.. Descendants<CheckBox>(window).Select(static box => box.Content?.ToString() ?? string.Empty)];

            CollectionAssert.Contains(boxes, "Word wrap", "The toggle of the page is a check box with its title.");
            Assert.IsTrue(Descendants<GroupBox>(window).Any(static box => (box.Header as string) == "View"), "The group is a box.");

            window.Close();

            Assert.IsNotNull(saved, "The size is handed to the host when the window closes.");
        });
    }

    [TestMethod]
    public void ASearchWithoutAMatch_ShowsItsMessage() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out _);

        try
        {
            model.SearchText = "no page has this";
            WpfTestHost.Flush();

            EmptyState message = Descendants<EmptyState>(window).Single(static state => state.IsVisible);
            TextBlock text = Descendants<TextBlock>(message).First();
            var hit = VisualTreeHelper.HitTest(window, text.TranslatePoint(new Point(text.ActualWidth / 2, text.ActualHeight / 2), window))?.VisualHit;

            Assert.AreSame(text, hit, "Nothing lies over the message.");
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void TheArrowKeys_GoThroughThePages() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out _);

        try
        {
            Assert.IsTrue(window.Activate());
            _ = Keyboard.Focus(Descendants<SearchBox>(window).First());

            foreach ((Key key, string page) in new[] { (Key.Down, "Documents"), (Key.Down, "Editor"), (Key.Down, "IrisScript"), (Key.Up, "Editor"), (Key.End, "Lua"), (Key.Home, "Documents") })
            {
                Press(key);
                Assert.AreEqual(page, model.SelectedPage?.Id, key.ToString());
                Assert.IsInstanceOfType(Keyboard.FocusedElement, typeof(TabItem), key + ": the focus stays in the list of the pages.");
            }
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void Cancel_ClosesTheWindow_AndDropsWhatWasChanged() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out Func<int> closed);

        try
        {
            OptionItemViewModel wrap = model.FindItem("editor.wordWrap") ?? throw new AssertFailedException("The setting is on a page.");

            wrap.ToggleValue = true;

            model.Cancel();

            Assert.IsFalse(window.IsVisible, "Cancel asks the window to close, and the behavior of the window does it.");
            Assert.AreEqual(1, closed());
            Assert.IsFalse(wrap.ToggleValue, "The draft is gone.");
            Assert.IsFalse(fixture.Settings.Get(s_wrap), "Nothing reached the settings.");
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void Ok_WritesWhatWasChanged_AndThenClosesTheWindow() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out Func<int> closed);

        try
        {
            (model.FindItem("editor.wordWrap") ?? throw new AssertFailedException("The setting is on a page.")).ToggleValue = true;

            WpfTestHost.Await(model.OkAsync());

            Assert.IsFalse(window.IsVisible);
            Assert.AreEqual(1, closed());
            Assert.IsTrue(fixture.Settings.Get(s_wrap), "The write came first, and the drafts that the closing window drops did not undo it.");
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void ClosingTheWindowItself_DropsTheDraftsThroughClosing() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel();
        OptionsWindow window = ShowOffScreen(model, out _);

        try
        {
            OptionItemViewModel wrap = model.FindItem("editor.wordWrap") ?? throw new AssertFailedException("The setting is on a page.");

            wrap.ToggleValue = true;

            window.Close();

            Assert.IsFalse(wrap.ToggleValue, "A window that is closed by its own button drops the drafts, as Cancel does.");
            Assert.IsFalse(fixture.Settings.Get(s_wrap));
        }
        finally
        {
            window.Close();
        }
    });

    [TestMethod]
    public void ACustomPageTallerThanTheWindow_Scrolls_UnlessItFillsThePage() => WpfTestHost.Run(() =>
    {
        using Fixture fixture = WpfTestHost.Await(Fixture.CreateAsync(_folder));

        OptionsViewModel model = fixture.CreateModel(new OptionsViewModelOptions
        {
            CustomPages = [new TallPage("Stacked", fillsPage: false), new TallPage("Table", fillsPage: true)]
        });

        FrameworkElement stacked = model.AllPages.Single(static page => page.Id == "Stacked").CustomContent!;
        FrameworkElement table = model.AllPages.Single(static page => page.Id == "Table").CustomContent!;

        var scroller = stacked as ScrollViewer;

        Assert.IsNotNull(scroller, "The window scrolls a page that does not do it by itself.");

        scroller.Measure(new Size(400.0, 300.0));
        scroller.Arrange(new Rect(0.0, 0.0, 400.0, 300.0));
        scroller.UpdateLayout();

        Assert.AreEqual(TallPage.ContentHeight - 300.0, scroller.ScrollableHeight, 1.0, "The whole page can be reached.");
        Assert.IsInstanceOfType(table, typeof(Border), "A page that fills the window gets its size and scrolls its own lists.");
    });

    // The arrow keys move the focus after the events of the key, so the key goes through the input of WPF.
    private static void Press(Key key)
    {
        var target = Keyboard.FocusedElement as UIElement;

        Assert.IsNotNull(target, "Something has the focus.");
        _ = InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(target), Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        WpfTestHost.Flush();
    }

    private static OptionsWindow ShowOffScreen(OptionsViewModel model, out Func<int> closed)
    {
        var window = new OptionsWindow(model, new Size(900, 640), static _ => { }) { ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };
        int count = 0;

        window.Closed += (_, _) => count++;
        window.Show();
        WpfTestHost.Flush();

        closed = () => count;

        return window;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T inner in Descendants<T>(child))
                yield return inner;
        }
    }

    private sealed class CountingStore(ISettingsStore inner) : ISettingsStore
    {
        public int Writes { get; private set; }

        /// <summary>Gets or sets an exception that a batch write throws, as a store that refuses a batch does.</summary>
        public Exception? ThrowOnBatch { get; set; }

        /// <summary>Gets or sets a result that a batch write returns instead of writing.</summary>
        public SettingsWriteResult? RefuseBatch { get; set; }

        public event EventHandler? Changed
        {
            add => inner.Changed += value;
            remove => inner.Changed -= value;
        }

        public string FilePath => inner.FilePath;

        public IReadOnlyDictionary<string, System.Text.Json.JsonElement> Values => inner.Values;

        public string? RejectionReason => inner.RejectionReason;

        public Task LoadAsync(CancellationToken cancellationToken = default)
            => inner.LoadAsync(cancellationToken);

        public Task ReloadAsync(CancellationToken cancellationToken = default)
            => inner.ReloadAsync(cancellationToken);

        public Task<SettingsWriteResult> SetValueAsync(string id, System.Text.Json.JsonElement? value, CancellationToken cancellationToken = default)
        {
            Writes++;

            return inner.SetValueAsync(id, value, cancellationToken);
        }

        public Task<SettingsWriteResult> SetValuesAsync(IReadOnlyList<KeyValuePair<string, System.Text.Json.JsonElement?>> values, CancellationToken cancellationToken = default)
        {
            if (ThrowOnBatch is not null)
                throw ThrowOnBatch;

            if (RefuseBatch is not null)
                return Task.FromResult(RefuseBatch);

            Writes++;

            return inner.SetValuesAsync(values, cancellationToken);
        }
    }

    private sealed class OwnerPage(string id, IReadOnlyCollection<string> owned) : IOptionsCustomPage
    {
        public string Id => id;

        public string Title => id;

        public IReadOnlyList<string> Keywords => [];

        public int Order => 5;

        public bool HasChanges => false;

        public IReadOnlyCollection<string> OwnedSettingIds => owned;

        public FrameworkElement CreateContent(OptionsViewModel owner)
            => new Border();

        public bool Search(string text)
            => false;

        public Task<string?> ApplyAsync(CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);

        public void Cancel() { }
    }

    private sealed class TallPage(string id, bool fillsPage) : IOptionsCustomPage
    {
        public const double ContentHeight = 1000.0;

        public string Id => id;

        public string Title => id;

        public IReadOnlyList<string> Keywords => [];

        public int Order => 5;

        public bool HasChanges => false;

        public bool FillsPage => fillsPage;

        public FrameworkElement CreateContent(OptionsViewModel owner)
            => new Border { Height = ContentHeight };

        public bool Search(string text)
            => false;

        public Task<string?> ApplyAsync(CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);

        public void Cancel() { }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SettingsRegistry _registry;

        private Fixture(string folder, SettingsRegistry registry, SettingsService settings)
        {
            _registry = registry;
            Settings = settings;
            UserFile = Path.Combine(folder, "user", "settings.json");
            ProjectFile = Path.Combine(folder, "project", ".tide", "settings.json");
        }

        public SettingsService Settings { get; }

        public string UserFile { get; }

        public string ProjectFile { get; }

        public static void WriteUser(string folder, string json)
        {
            string path = Path.Combine(folder, "user", "settings.json");

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
            File.WriteAllText(path, json);
        }

        public static async Task<Fixture> CreateAsync(string folder, params SettingDescriptor[] extra)
        {
            var registry = new SettingsRegistry();

            _ = registry.Register([s_wrap, s_undo, s_family, s_autoSave, s_oldCompiler, s_include, s_lua, .. extra]);

            var user = new WorkbenchSettingsStore(Path.Combine(folder, "user", "settings.json"));
            var project = new WorkbenchSettingsStore(Path.Combine(folder, "project", ".tide", "settings.json"));

            await user.LoadAsync();
            await project.LoadAsync();

            return new Fixture(folder, registry, new SettingsService(registry, user, project));
        }

        public OptionsViewModel CreateModel(OptionsViewModelOptions? options = null)
            => new(_registry, Settings, new LocalizationService(), options);

        public void Dispose()
            => Settings.Dispose();
    }
}
