using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using Microsoft.Extensions.Logging.Abstractions;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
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

            Assert.IsFalse(picker.UseInAllApps, "a reset keeps an app that left the suite out of it");
            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id);
        });
    }

    [TestMethod]
    public void AResetOutsideTheSuite_StoresDarkForThisAppOnly()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "WadTool": false } }""");

            harness.Service.ApplyStored();

            using ThemePickerViewModel picker = harness.CreatePicker();

            picker.SelectDefault();
            await picker.CommitAsync();

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("darkui.black", state.ThemeId, "the other apps keep the shared theme");
            Assert.IsFalse(state.Apps[App]);
            Assert.AreEqual("darkui.dark", harness.Service.Current.Id);
            CollectionAssert.AreEqual(new[] { "darkui.dark" }, harness.Saved);
        });
    }

    [TestMethod]
    public void AResetInTheSuite_SharesDarkWithTheOtherApps()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light", """{ "theme": "darkui.black", "base": "darkui.black", "apps": { "WadTool": true } }""");

            harness.Service.ApplyStored();

            using ThemePickerViewModel picker = harness.CreatePicker();

            picker.SelectDefault();

            Assert.IsTrue(picker.UseInAllApps);

            await picker.CommitAsync();

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("darkui.dark", state.ThemeId);
            Assert.AreEqual("darkui.dark", state.BaseId);
            Assert.IsTrue(state.Apps[App]);
        });
    }

    [TestMethod]
    [DataRow("""{ "theme": "darkui.black", "theme": "darkui.classic", "apps": { "WadTool": true } }""", DisplayName = "a member named twice")]
    [DataRow("""{ "theme": "darkui.black", "apps": { "WadTool": true, "WadTool": false } }""", DisplayName = "an app named twice")]
    [DataRow("""{ "theme": "darkui.bl""", DisplayName = "a partial file")]
    [DataRow("""[ "darkui.black" ]""", DisplayName = "not an object")]
    public void ASharedFileThatCannotBeUsed_KeepsTheAppsOwnTheme_AndIsWrittenAnewOnTheNextPick(string content)
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light", content);

            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
            Assert.IsFalse(harness.Service.UsesSuiteTheme);
            Assert.IsTrue(ReadFails(harness.SuiteFile), "the file reads as invalid");

            using ThemePickerViewModel picker = harness.CreatePicker();

            picker.UseInAllApps = true;
            await picker.CommitAsync();

            Assert.IsFalse(picker.HasIssues, "nothing vanished");

            SuiteThemeState state = harness.ReadFile();

            Assert.AreEqual("darkui.light", state.ThemeId);
            Assert.IsTrue(state.Apps[App]);
        });
    }

    [TestMethod]
    public void TheAppName_IsWrittenInItsOwnCase_AndReplacesAKeyThatDiffersOnlyInCase()
    {
        using var folder = new TempFolder();
        string path = Path.Combine(folder.Path, SuiteThemeOptions.FileName);

        File.WriteAllText(path, """{ "theme": "darkui.light", "apps": { "wadtool": false, "TombEditor": true } }""");

        SuiteThemeFile.Write(path, App, usesSuiteTheme: true, themeId: null, baseId: null);

        JsonObject? apps = JsonNode.Parse(File.ReadAllText(path))?["apps"] as JsonObject;

        Assert.IsNotNull(apps);
        CollectionAssert.AreEquivalent(new[] { "TombEditor", App }, apps.Select(static app => app.Key).ToArray());
        Assert.IsTrue(apps[App]?.GetValue<bool>());
    }

    [TestMethod]
    public void WritersThatRunTogether_LoseNoChange()
    {
        using var folder = new TempFolder();
        string path = Path.Combine(folder.Path, SuiteThemeOptions.FileName);
        string[] apps = [.. Enumerable.Range(0, 8).Select(static index => "App" + index)];
        using var start = new Barrier(apps.Length);

        Parallel.ForEach(apps, new ParallelOptions { MaxDegreeOfParallelism = apps.Length }, app =>
        {
            start.SignalAndWait();
            SuiteThemeFile.Write(path, app, usesSuiteTheme: true, themeId: null, baseId: null);
        });

        CollectionAssert.AreEquivalent(apps, SuiteThemeFile.Read(path).Apps.Keys.ToArray());
        Assert.AreEqual(0, Directory.GetFiles(folder.Path, "*.tmp").Length);
        Assert.IsFalse(File.Exists(path + ".lock"), "the lock goes with its last holder");
    }

    [TestMethod]
    public void AppsThatStartTogether_OnlyTheFirstSharesItsTheme()
    {
        using var folder = new TempFolder();
        string path = Path.Combine(folder.Path, SuiteThemeOptions.FileName);
        (string App, string Own)[] apps = [(SuiteThemeOptions.TombEditor, "darkui.light"), (SuiteThemeOptions.WadTool, "darkui.black")];
        var links = apps.Select(app => new SuiteThemeLink(new SuiteThemeOptions(path, app.App), NullLogger.Instance)).ToArray();
        using var start = new Barrier(apps.Length);

        Parallel.For(0, apps.Length, new ParallelOptions { MaxDegreeOfParallelism = apps.Length }, index =>
        {
            start.SignalAndWait();
            links[index].Resolve(apps[index].Own, BuiltInThemes.Find);
        });

        SuiteThemeState state = SuiteThemeFile.Read(path);
        int first = Array.FindIndex(apps, app => app.Own == state.ThemeId);

        Assert.IsTrue(first >= 0, "the shared theme is the theme of one of them");
        Assert.IsTrue(links[first].UsesSuiteTheme);
        Assert.IsFalse(links[1 - first].UsesSuiteTheme, "the other one keeps its own theme on screen");
        Assert.IsTrue(state.Apps[apps[first].App]);
        Assert.IsFalse(state.Apps[apps[1 - first].App]);
    }

    [TestMethod]
    public void AReadOnlyFolder_KeepsTheAppsOwnTheme_AndAPickStillStoresItsOwnChoice()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.light");
            string folder = Path.GetDirectoryName(harness.SuiteFile) ?? throw new AssertFailedException("the file has a folder");

            using (DenyWrites(folder))
            {
                harness.Service.ApplyStored();

                Assert.AreEqual("darkui.light", harness.Service.Current.Id);

                await harness.Service.SelectAsync("darkui.black", useSuiteTheme: true);

                Assert.AreEqual("darkui.black", harness.Service.Current.Id);
                CollectionAssert.AreEqual(new[] { "darkui.black" }, harness.Saved, "the app's own store is written");
                Assert.IsFalse(File.Exists(harness.SuiteFile));
            }
        });
    }

    [TestMethod]
    public void TheWatcher_IgnoresTheAppsOwnWrite()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.dark");

            harness.Service.ApplyStored();
            harness.Service.StartWatching();

            await harness.Service.SelectAsync("darkui.light", useSuiteTheme: true);

            int applied = 0;
            int stored = 0;

            void CountApply(ThemeDefinition theme)
                => applied++;

            ThemeManager.ThemeDefinitionChanged += CountApply;
            harness.Service.StoredChanged += (_, _) => stored++;

            try
            {
                // The debounce is 50 ms: well past it, the own write was read and changed nothing.
                await Task.Delay(600);
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= CountApply;
            }

            Assert.AreEqual(0, applied, "no theme is applied again");
            Assert.AreEqual(0, stored);
            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
        });
    }

    [TestMethod]
    public void ARemoteChangeDuringAPreview_WaitsForThePreviewToEnd()
    {
        DispatcherTest.Run(async () =>
        {
            using var harness = new Harness("darkui.dark");

            harness.Service.ApplyStored();
            harness.Service.StartWatching();
            harness.Service.Preview("darkui.classic");

            int stored = 0;

            harness.Service.StoredChanged += (_, _) => stored++;

            SuiteThemeFile.Write(harness.SuiteFile, SuiteThemeOptions.TombEditor, usesSuiteTheme: true, themeId: "darkui.black", baseId: "darkui.black");

            await DispatcherTest.WaitUntilAsync(() => harness.Service.StoredId == "darkui.black", TimeSpan.FromSeconds(10), "the new shared theme to be read");

            Assert.AreEqual(1, stored);
            Assert.AreEqual("darkui.classic", harness.Service.Current.Id, "the preview stays on screen");

            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.black", harness.Service.Current.Id, "the end of the preview shows the new shared theme");
        });
    }

    // A derived exception (the reader's own) counts as the JSON exception that the readers of the file catch.
    private static bool ReadFails(string path)
    {
        try
        {
            SuiteThemeFile.Read(path);

            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }

    // Denies the current user the right to add files to a folder until the result is disposed.
    private static IDisposable DenyWrites(string folder)
    {
        var info = new DirectoryInfo(folder);
        DirectorySecurity security = info.GetAccessControl();
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User ?? throw new AssertFailedException("the test runs as a user");
        var rule = new FileSystemAccessRule(user, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories, AccessControlType.Deny);

        security.AddAccessRule(rule);
        info.SetAccessControl(security);

        return new Restore(() =>
        {
            DirectorySecurity current = info.GetAccessControl();

            current.RemoveAccessRule(rule);
            info.SetAccessControl(current);
        });
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose()
            => restore();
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
