using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json.Nodes;
using TestSupport;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The suite theme (F43, owner decision 58): one shared file for Tomb Editor, Wad Tool, Sound Tool and TombIDE, "Use this theme in all apps" beside each
/// picker, on by default and off where the themes of the apps differ at the first start after the update, a running application that follows a change,
/// and the DarkUI base of a shared theme that an application does not have.
/// </summary>
[TestClass]
public class SuiteThemeTests
{
    private const string App = SuiteThemeOptions.WadTool;

    private const string Paper = """{ "name": "Paper", "type": "light", "darkui": { "base": "darkui.classic" }, "colors": { "editor.background": "#FAFAF0" } }""";

    [TestMethod]
    public void TheFile_KeepsWhatItDoesNotKnow_AndTheChoiceOfEachApp()
    {
        using var folder = new TempFolder();
        string path = Path.Combine(folder.Path, SuiteThemeOptions.FileName);

        File.WriteAllText(path, """{ "theme": "darkui.light", "base": "darkui.light", "apps": { "TombEditor": true }, "later": 7 }""");

        SuiteThemeFile.Write(path, App, usesSuiteTheme: false, themeId: null, baseId: null);

        SuiteThemeState state = SuiteThemeFile.Read(path);

        Assert.AreEqual("darkui.light", state.ThemeId, "a choice to stay out keeps the shared theme");
        Assert.AreEqual("darkui.light", state.BaseId);
        Assert.IsTrue(state.Apps["TombEditor"]);
        Assert.IsFalse(state.Apps[App]);
        Assert.AreEqual(7, JsonNode.Parse(File.ReadAllText(path))?["later"]?.GetValue<int>(), "a member that this version does not know is kept");
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.tmp").Length, "the file beside it is moved over the old one");

        SuiteThemeFile.Write(path, App, usesSuiteTheme: true, themeId: "user.paper", baseId: "darkui.classic");

        state = SuiteThemeFile.Read(path);

        Assert.AreEqual("user.paper", state.ThemeId);
        Assert.AreEqual("darkui.classic", state.BaseId);
        Assert.IsTrue(state.Apps[App]);
        Assert.AreSame(SuiteThemeState.Empty, SuiteThemeFile.Read(Path.Combine(folder.Path, "none.json")));
    }

    [TestMethod]
    public void TheFirstStart_WithoutASharedTheme_JoinsTheSuite_AndSharesItsOwnTheme()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");

            harness.Service.ApplyStored();

            Assert.IsTrue(harness.Service.HasSuite);
            Assert.IsTrue(harness.Service.UsesSuiteTheme, "on by default");
            Assert.AreEqual("darkui.light", harness.Service.Current.Id, "nothing on screen changes");

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("darkui.light", state.ThemeId);
            Assert.AreEqual("darkui.light", state.BaseId);
            Assert.IsTrue(state.Apps[App]);
        });
    }

    [TestMethod]
    public void TheFirstStart_WithTheSameTheme_JoinsTheSuite()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(null, """{ "theme": "darkui.dark", "base": "darkui.dark", "apps": { "TombEditor": true } }""");

            harness.Service.ApplyStored();

            Assert.IsTrue(harness.Service.UsesSuiteTheme, "an empty store is Dark, the shared theme");
            Assert.IsTrue(harness.ReadFile().Apps[App]);
        });
    }

    [TestMethod]
    public void TheFirstStart_WithAnotherTheme_StaysOutOfTheSuite_AndKeepsItsOwnTheme()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "TombEditor": true } }""");

            harness.Service.ApplyStored();

            Assert.IsFalse(harness.Service.UsesSuiteTheme);
            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
            Assert.AreEqual("darkui.light", harness.Service.StoredId);

            SuiteThemeState state = harness.ReadFile();

            Assert.IsFalse(state.Apps[App], "the decision is written once");
            Assert.AreEqual("darkui.black", state.ThemeId, "the other apps keep the shared theme");
        });
    }

    [TestMethod]
    public void AnAppInTheSuite_StartsOnTheSharedTheme_WhateverItsOwnStoreHolds()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "WadTool": true } }""");

            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.black", harness.Service.Current.Id);
            Assert.AreEqual("darkui.black", harness.Service.StoredId);
            Assert.AreEqual(0, harness.Saved.Count, "its own store is not written at startup");
        });
    }

    [TestMethod]
    public void APick_InTheSuite_SharesTheThemeAndItsBase_AndAPickOutsideKeepsTheSharedTheme()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.dark", seed: folder => folder.Write("paper.json", Paper));

            harness.Service.ApplyStored();

            await harness.Service.SelectAsync("user.paper", useSuiteTheme: true);

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("user.paper", state.ThemeId);
            Assert.AreEqual("darkui.classic", state.BaseId, "the base of the darkui object");
            Assert.IsTrue(state.Apps[App]);
            CollectionAssert.AreEqual(new[] { "user.paper" }, harness.Saved, "the app's own store follows the pick too");

            await harness.Service.SelectAsync("darkui.light", useSuiteTheme: false);

            state = harness.ReadFile();

            Assert.AreEqual("user.paper", state.ThemeId, "an app that leaves the suite does not change the theme of the others");
            Assert.IsFalse(state.Apps[App]);
            Assert.IsFalse(harness.Service.UsesSuiteTheme);
            Assert.AreEqual("darkui.light", harness.Service.StoredId);
        });
    }

    [TestMethod]
    public void ASharedThemeThatTheAppDoesNotHave_ShowsItsDarkUiBase_AndTheMissingLineSaysSo()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.dark", """{ "theme": "user.gone", "base": "darkui.light", "apps": { "WadTool": true } }""");

            harness.Service.ApplyStored();

            Assert.IsTrue(harness.Service.IsStoredMissing);
            Assert.AreEqual("darkui.light", harness.Service.Current.Id, "the base, not Dark");
            Assert.AreEqual("darkui.light", harness.Service.FallbackEntry.Id);
            Assert.AreEqual("Light", ThemeManager.Current.Name);

            using ThemePickerViewModel picker = harness.CreatePicker();

            Assert.IsTrue(picker.SelectedItem?.IsMissing);
            CollectionAssert.Contains(picker.Issues, "The theme \"user.gone\" was not found in the themes folder. Light is shown until it returns.");
        });
    }

    [TestMethod]
    public void ASharedThemeWithoutABase_ShowsTheDarkUiThemeOfItsKind()
    {
        StaUiThread.Run(() =>
        {
            const string Night = """{ "name": "Night", "type": "hc", "colors": { "editor.background": "#000000" } }""";

            using var harness = new Harness("darkui.dark", seed: folder => folder.Write("night.json", Night));
            ThemeCatalogEntry night = harness.Service.Catalog.Find("user.night") ?? throw new AssertFailedException("the theme is listed");

            Assert.AreSame(BuiltInThemes.Black, SuiteThemeLink.GetBase(night));
            Assert.AreSame(BuiltInThemes.Light, SuiteThemeLink.GetBase(night with { Kind = VsCodeThemeKind.Light }));
            Assert.AreSame(BuiltInThemes.Classic, SuiteThemeLink.GetBase(ThemeCatalogEntry.ForBuiltIn(BuiltInThemes.Classic)));
        });
    }

    [TestMethod]
    public void ARunningApp_FollowsTheSharedThemeThatAnotherAppStores_OnTheUiThread()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.dark");

            harness.Service.ApplyStored();
            harness.Service.StartWatching();

            using ThemePickerViewModel picker = harness.CreatePicker();

            int uiThread = Environment.CurrentManagedThreadId;
            int raisedOn = -1;

            harness.Service.StoredChanged += (_, _) => raisedOn = Environment.CurrentManagedThreadId;

            SuiteThemeFile.Write(harness.SuiteFile, SuiteThemeOptions.TombEditor, usesSuiteTheme: true, themeId: "darkui.light", baseId: "darkui.light");

            await DispatcherTest.WaitUntilAsync(() => harness.Service.Current.Id == "darkui.light", TimeSpan.FromSeconds(10), "the shared theme to be applied");

            Assert.AreEqual(uiThread, raisedOn);
            Assert.AreEqual("darkui.light", harness.Service.StoredId);
            Assert.AreEqual("darkui.light", picker.SelectedItem?.Id, "an open picker selects the new theme");
            Assert.IsFalse(picker.HasChanges);
        });
    }

    [TestMethod]
    public void AnAppOutsideTheSuite_KeepsItsThemeWhenTheSharedThemeChanges()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "WadTool": false } }""");

            harness.Service.ApplyStored();
            harness.Service.StartWatching();

            int stored = 0;

            harness.Service.StoredChanged += (_, _) => stored++;

            SuiteThemeFile.Write(harness.SuiteFile, SuiteThemeOptions.TombEditor, usesSuiteTheme: true, themeId: "darkui.classic", baseId: "darkui.classic");

            // The debounce is 50 ms: well past it, nothing changed.
            await Task.Delay(600);

            Assert.AreEqual(0, stored);
            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
        });
    }

    [TestMethod]
    public void TheBox_FollowsTheService_AndIsAChangeOfThePicker()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "TombEditor": true } }""");

            harness.Service.ApplyStored();

            using ThemePickerViewModel picker = harness.CreatePicker();

            Assert.IsTrue(picker.HasSuite);
            Assert.IsFalse(picker.UseInAllApps, "the themes differed at the first start");
            Assert.IsFalse(picker.HasChanges);

            picker.UseInAllApps = true;

            Assert.IsTrue(picker.HasChanges, "checking the box alone is a change to apply");

            picker.Revert();

            Assert.IsFalse(picker.UseInAllApps);
            Assert.IsFalse(picker.HasChanges);

            picker.SelectDefault();

            Assert.IsTrue(picker.UseInAllApps, "the default is on");
            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id);
        });
    }

    [TestMethod]
    public void CheckingTheBoxAndApplying_MakesTheSelectedThemeTheThemeOfEveryApp()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "TombEditor": true } }""");

            harness.Service.ApplyStored();

            using ThemePickerViewModel picker = harness.CreatePicker();

            picker.UseInAllApps = true;

            await picker.CommitAsync();

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("darkui.light", state.ThemeId, "the theme of this app becomes the shared one");
            Assert.IsTrue(state.Apps[App]);
            Assert.IsTrue(harness.Service.UsesSuiteTheme);
            Assert.IsFalse(picker.HasChanges);
        });
    }

    [TestMethod]
    public void WithoutASuite_TheBoxIsHidden_AndNoFileIsWritten()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light", withSuite: false);

            harness.Service.ApplyStored();

            using ThemePickerViewModel picker = harness.CreatePicker();

            Assert.IsFalse(picker.HasSuite);
            Assert.IsFalse(harness.Service.UsesSuiteTheme);

            picker.UseInAllApps = true;

            Assert.IsFalse(picker.HasChanges, "the box means nothing without a suite");
            Assert.IsFalse(File.Exists(harness.SuiteFile));
        });
    }

    private sealed class Harness : IDisposable
    {
        private readonly TempFolder _bundled = new();
        private readonly TempFolder _configs = new();
        private string? _stored;

        public Harness(string? stored, string? suiteFile = null, Action<TempFolder>? seed = null, bool withSuite = true)
        {
            _stored = stored;
            Folder = new TempFolder();
            SuiteFile = Path.Combine(_configs.Path, SuiteThemeOptions.FileName);

            _bundled.Write("themes.json", """{ "themes": [] }""");

            if (suiteFile is not null)
                File.WriteAllText(SuiteFile, suiteFile);

            seed?.Invoke(Folder);

            AppThemeOptions options = new(ThemeSelectionStore.FromDelegates(() => _stored, Save), Folder.Path)
            {
                BundledFolder = _bundled.Path,
                ExtractionFolder = Folder.ExtractionPath,
                Debounce = TimeSpan.FromMilliseconds(50),
                Suite = withSuite ? new SuiteThemeOptions(SuiteFile, App) : null
            };

            Service = new AppThemeService(options, NullLogger<AppThemeService>.Instance);
        }

        public TempFolder Folder { get; }

        public string SuiteFile { get; }

        public AppThemeService Service { get; }

        public List<string> Saved { get; } = [];

        public ThemePickerViewModel CreatePicker()
            => new(Service, new LocalizationService()) { PreviewDelay = TimeSpan.Zero };

        public SuiteThemeState ReadFile()
            => SuiteThemeFile.Read(SuiteFile);

        public void Dispose()
        {
            Service.Dispose();
            ThemeManager.SetContributor(null);
            ThemeManager.Apply(Theme.Dark);

            Folder.Dispose();
            _configs.Dispose();
            _bundled.Dispose();
        }

        private ValueTask Save(string id, CancellationToken cancellationToken)
        {
            Saved.Add(id);
            _stored = id;

            return ValueTask.CompletedTask;
        }
    }
}
