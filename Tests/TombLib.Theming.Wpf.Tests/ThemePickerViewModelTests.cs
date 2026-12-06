using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.Logging.Abstractions;
using System.Windows.Threading;
using TestSupport;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The view model of the theme picker (slice P1, R9 plan sections 5 and 8.4): the lines and their groups, the line of a stored theme that is missing,
/// the preview after the delay, the commit, the revert, the problems that are listed, and the brightness flag. The tests run on the one UI thread of the
/// test project, and a theme service of their own owns the contributor slot while a test runs.
/// </summary>
[TestClass]
public class ThemePickerViewModelTests
{
    private const string Mine = """{ "name": "Mine", "type": "dark", "colors": { "sideBar.background": "#102030" } }""";

    private const string NightTheme = """{ "name": "Night", "type": "dark", "colors": { "sideBar.background": "#0A0A20" } }""";

    [TestMethod]
    public void TheLines_AreGroupedByWhereTheyCameFrom_AndTheBuiltInNamesAreLocalized()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(seed: folder => folder.Write("mine.json", Mine));
            using var picker = harness.CreatePicker();

            // The built-in themes first, in the order of the list, under DarkUI; the entries keep the built-in names, the picker localizes what it shows.
            CollectionAssert.AreEqual(BuiltInThemes.All.Select(static theme => theme.Id).ToArray(), picker.Items.Take(5).Select(static item => item.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "Dark", "Light", "Black", "Classic", "Dark (Original)" }, picker.Items.Take(5).Select(static item => item.Label).ToArray());
            Assert.IsTrue(picker.Items.Take(5).All(static item => item.Group == "DarkUI" && !item.IsMissing));
            CollectionAssert.AreEqual(BuiltInThemes.All.Select(static theme => theme.Name).ToArray(), harness.Service.Catalog.Entries.Take(5).Select(static entry => entry.Label).ToArray());

            ThemePickerItem night = picker.Items.Single(static item => item.Id == "sample.night");

            Assert.AreEqual("Night", night.Label);
            Assert.AreEqual("Sample Pack", night.Group, "a bundled theme is grouped by its origin");

            ThemePickerItem mine = picker.Items.Single(static item => item.Id == "user.mine");

            Assert.AreEqual("Mine", mine.Label, "a file theme shows its own name");
            Assert.AreEqual("Your themes", mine.Group);

            CollectionAssert.AreEqual(new[] { "DarkUI", "Sample Pack", "Your themes" }, picker.Items.Select(static item => item.Group).Distinct().ToArray());
        });
    }

    [TestMethod]
    public void ThePickerOpensOnTheStoredTheme_WithNothingToApplyOrToRevert()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.light", picker.SelectedItem?.Id);
            Assert.IsFalse(picker.HasChanges);
            Assert.IsFalse(picker.HasIssues);
            Assert.IsFalse(picker.IsBrightnessApplicable);
            Assert.AreEqual(0, harness.Saved.Count);
        });
    }

    [TestMethod]
    public void AnEmptyStore_SelectsDark()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker();

            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id);
            Assert.IsFalse(picker.HasChanges);
            Assert.IsTrue(picker.IsBrightnessApplicable);
        });
    }

    [TestMethod]
    public void AStoredIdThatNoThemeHas_IsAMissingLine_WithAnIssue_AndComesBackWithItsFile()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("user.mine");

            harness.Service.ApplyStored();

            using var picker = harness.CreatePicker();

            ThemePickerItem missing = picker.Items.Single(static item => item.IsMissing);

            Assert.AreEqual("user.mine", missing.Id);
            Assert.AreEqual("user.mine (missing)", missing.Label);
            Assert.AreSame(missing, picker.SelectedItem, "the picker shows what is stored");
            Assert.IsFalse(picker.HasChanges);
            Assert.IsTrue(picker.HasIssues);
            Assert.IsTrue(picker.Issues.Any(static issue => issue.Contains("user.mine", StringComparison.Ordinal)), string.Join(" | ", picker.Issues));
            Assert.AreEqual("Dark", ThemeManager.Current.Name, "Dark is shown until the theme returns");

            // The file comes back: the service applies it, and the line is a real one.
            harness.Folder.Write("mine.json", Mine);
            harness.Service.Reload();

            Assert.IsFalse(picker.Items.Any(static item => item.IsMissing));
            Assert.AreEqual("user.mine", picker.SelectedItem?.Id);
            Assert.AreEqual("Mine", picker.SelectedItem?.Label);
            Assert.IsFalse(picker.HasIssues);
            Assert.AreEqual("Mine", ThemeManager.Current.Name);
        });
    }

    [TestMethod]
    public void SelectingTheMissingLine_ShowsTheFallback_AndCommitStoresNothing()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("user.gone");

            harness.Service.ApplyStored();

            using var picker = harness.CreatePicker();
            ThemePickerItem missing = picker.SelectedItem.Required();

            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");

            Assert.AreEqual("Light", ThemeManager.Current.Name);
            Assert.IsTrue(picker.HasChanges);

            picker.SelectedItem = missing;

            Assert.AreEqual("Dark", ThemeManager.Current.Name);
            Assert.IsFalse(picker.HasChanges);

            Task commit = picker.CommitAsync();

            Assert.IsTrue(commit.IsCompletedSuccessfully);
            Assert.AreEqual(0, harness.Saved.Count);
            Assert.AreEqual("user.gone", harness.Service.StoredId);
        });
    }

    [TestMethod]
    public void ASelection_IsPreviewedOnceAfterTheDelay_AndNothingIsSaved()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker(TimeSpan.FromMilliseconds(120));
            var applied = new List<string>();

            harness.Service.ApplyStored();
            ThemeManager.ThemeDefinitionChanged += Record;

            try
            {
                // Three steps of the arrow keys within the delay make one swap, for the theme that the last step selected.
                picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");
                picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.black");
                picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.classic");

                Assert.AreEqual(0, applied.Count, "nothing is swapped before the delay is over");
                Assert.IsTrue(picker.HasChanges);

                PumpUntil(() => applied.Count > 0, "the preview");
                PumpFor(TimeSpan.FromMilliseconds(250));

                CollectionAssert.AreEqual(new[] { "Classic" }, applied);
                Assert.AreEqual(0, harness.Saved.Count, "a preview never stores");
                Assert.AreEqual(string.Empty, harness.Service.StoredId);
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= Record;
            }

            void Record(ThemeDefinition definition)
                => applied.Add(definition.Name);
        });
    }

    [TestMethod]
    public void CommitAsync_StoresTheSelectionOnce()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.black");

            Assert.IsTrue(picker.HasChanges);

            Task commit = picker.CommitAsync();

            Assert.IsTrue(commit.IsCompletedSuccessfully);
            CollectionAssert.AreEqual(new[] { "darkui.black" }, harness.Saved);
            Assert.AreEqual("darkui.black", harness.Service.StoredId);
            Assert.IsFalse(picker.HasChanges);
            Assert.AreEqual("Black", ThemeManager.Current.Name);

            // Closing after the commit has nothing to undo.
            picker.Revert();

            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.AreEqual("darkui.black", picker.SelectedItem?.Id);
        });
    }

    [TestMethod]
    public void CommitAsync_BeforeThePreviewDelayIsOver_AppliesAndStoresTheSelection()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker(TimeSpan.FromSeconds(30));

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");

            Assert.AreEqual("Dark", ThemeManager.Current.Name, "still waiting for the delay");

            Task commit = picker.CommitAsync();

            Assert.IsTrue(commit.IsCompletedSuccessfully);
            Assert.AreEqual("Light", ThemeManager.Current.Name);
            CollectionAssert.AreEqual(new[] { "darkui.light" }, harness.Saved);
        });
    }

    [TestMethod]
    public void Revert_ShowsTheStoredThemeAgain_AndSelectsItsLine()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.black");

            Assert.AreEqual("Black", ThemeManager.Current.Name);

            picker.Revert();

            Assert.AreEqual("Light", ThemeManager.Current.Name);
            Assert.AreEqual("darkui.light", picker.SelectedItem?.Id);
            Assert.IsFalse(picker.HasChanges);
            Assert.AreEqual(0, harness.Saved.Count);
        });
    }

    [TestMethod]
    public void Revert_WhenNothingWasPreviewed_SwapsNothing()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            using var picker = harness.CreatePicker();
            int swaps = 0;

            harness.Service.ApplyStored();
            ThemeManager.ThemeDefinitionChanged += Count;

            try
            {
                picker.Revert();
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= Count;
            }

            Assert.AreEqual(0, swaps);

            void Count(ThemeDefinition definition)
                => swaps++;
        });
    }

    [TestMethod]
    public void Revert_CancelsAPreviewThatIsStillWaiting()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker(TimeSpan.FromMilliseconds(80));

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");
            picker.Revert();

            PumpFor(TimeSpan.FromMilliseconds(250));

            Assert.AreEqual("Dark", ThemeManager.Current.Name, "the cancelled preview does not fire");
            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id);
        });
    }

    [TestMethod]
    public void TheProblemsOfTheThemesFolder_AreListedWithTheirFile_AndTheOthersStillShow()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(seed: folder =>
            {
                folder.Write("broken.json", "{\n  \"name\": \"Broken\",\n  \"colors\": { oops }\n}");
                folder.Write("sloppy.json", """{ "name": "Sloppy", "type": "dark", "darkui": { "textRendering": "sharp" } }""");
                folder.Write("mine.json", Mine);
            });

            using var picker = harness.CreatePicker();

            Assert.IsTrue(picker.HasIssues);
            Assert.IsTrue(picker.Issues.Any(static issue => issue.StartsWith("broken.json (", StringComparison.Ordinal)), "the file and the place of the fault: " + string.Join(" | ", picker.Issues));
            Assert.IsTrue(picker.Issues.Any(static issue => issue.StartsWith("sloppy.json", StringComparison.Ordinal)), "the problem of the darkui section");
            Assert.IsTrue(picker.Items.Any(static item => item.Id == "user.mine"));
            Assert.IsTrue(picker.Items.Any(static item => item.Id == "user.sloppy"), "a theme with a faulty section is still listed");
            Assert.IsFalse(picker.Items.Any(static item => item.Label == "Broken"));
        });
    }

    [TestMethod]
    public void TheProblemsOfTheShownTheme_AreListedOnceItIsPreviewed_AndGoWithIt()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(seed: folder => folder.Write("sloppy.json", """{ "name": "Sloppy", "type": "dark", "darkui": { "Color_Nope": "#FFFFFF" } }"""));
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();

            int before = picker.Issues.Count;

            picker.SelectedItem = picker.Items.Single(static item => item.Id == "user.sloppy");

            // The catalog read named the fault already; the resolver's own line for the same fault is not listed twice.
            Assert.AreEqual(before, picker.Issues.Count, string.Join(" | ", picker.Issues));

            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.dark");

            Assert.AreEqual(before, picker.Issues.Count);
        });
    }

    [TestMethod]
    public void TheBrightnessFlag_IsOnForTheBuiltInDarkThemeOnly()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(seed: folder => folder.Write("mine.json", Mine));
            using var picker = harness.CreatePicker();
            var changed = new List<string?>();

            picker.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            Assert.IsTrue(picker.IsBrightnessApplicable);

            foreach (string id in new[] { "darkui.light", "darkui.black", "darkui.dark-original", "user.mine", "sample.night" })
            {
                picker.SelectedItem = picker.Items.Single(item => item.Id == id);

                Assert.IsFalse(picker.IsBrightnessApplicable, id);
            }

            Assert.IsTrue(changed.Contains(nameof(ThemePickerViewModel.IsBrightnessApplicable)));

            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.dark");

            Assert.IsTrue(picker.IsBrightnessApplicable);
        });
    }

    [TestMethod]
    public void SelectDefault_SelectsDark_AndPreviewsIt()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();
            picker.SelectDefault();

            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id);
            Assert.AreEqual("Dark", ThemeManager.Current.Name);
            Assert.IsTrue(picker.HasChanges, "the default is not stored until the window commits");
            Assert.AreEqual(0, harness.Saved.Count);
        });
    }

    [TestMethod]
    public void TheScopeNote_IsShownWhenTheShellKeepsItsColours()
    {
        StaUiThread.Run(() =>
        {
            using (var following = new Harness())
            using (var picker = following.CreatePicker())
            {
                Assert.IsNull(picker.ScopeNote);
                Assert.IsFalse(picker.HasScopeNote);
            }

            using (var framed = new Harness(shellFollowsTheme: false))
            using (var picker = framed.CreatePicker())
            {
                Assert.IsTrue(picker.HasScopeNote);
                Assert.IsFalse(string.IsNullOrWhiteSpace(picker.ScopeNote));
            }
        });
    }

    [TestMethod]
    public void OpenFolderCommand_CreatesTheFolder_AndOpensIt()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var opened = new List<string>();
            using var picker = harness.CreatePicker(open: opened.Add);

            Directory.Delete(harness.Folder.Path);

            picker.OpenFolderCommand.Execute(null);

            CollectionAssert.AreEqual(new[] { harness.Folder.Path }, opened);
            Assert.IsTrue(Directory.Exists(harness.Folder.Path));
            Assert.IsFalse(picker.HasIssues);
        });
    }

    [TestMethod]
    public void OpenFolderCommand_ThatFails_IsListedAndDoesNotThrow()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker(open: _ => throw new IOException("No explorer here."));

            picker.OpenFolderCommand.Execute(null);

            Assert.IsTrue(picker.Issues.Contains("No explorer here."), string.Join(" | ", picker.Issues));
        });
    }

    [TestMethod]
    public void ReloadCommand_ReadsTheFolderAgain_AndTheNewFileShows()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            using var picker = harness.CreatePicker();

            Assert.IsFalse(picker.Items.Any(static item => item.Id == "user.mine"));

            harness.Folder.Write("mine.json", Mine);
            picker.ReloadCommand.Execute(null);

            Assert.AreEqual("Your themes", picker.Items.Single(static item => item.Id == "user.mine").Group);

            harness.Folder.Write("oops.json", "{ nope");
            picker.ReloadCommand.Execute(null);

            Assert.IsTrue(picker.HasIssues);
        });
    }

    [TestMethod]
    public void ASelectedFileThatGoesAway_IsListedAsAnIssue_NotThrown_AndTheStoredThemeIsShownAgain()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness(seed: folder => folder.Write("mine.json", Mine));
            using var picker = harness.CreatePicker();

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "user.mine");

            Assert.AreEqual("Mine", ThemeManager.Current.Name);

            File.Delete(Path.Combine(harness.Folder.Path, "mine.json"));
            harness.Service.Reload();

            Assert.IsFalse(picker.Items.Any(static item => item.Id == "user.mine"), "the line went with the file");
            Assert.AreEqual(BuiltInThemes.Dark.Id, picker.SelectedItem?.Id, "the selection went back to the stored line");
            Assert.AreEqual("Dark", ThemeManager.Current.Name, "the preview of the lost theme gave way to the stored one");
            Assert.IsTrue(picker.Issues.Any(static issue => issue.Contains("user.mine", StringComparison.Ordinal)), string.Join(" | ", picker.Issues));
            Assert.IsFalse(picker.HasChanges);
        });
    }

    [TestMethod]
    public void CommitAsync_WithoutAChange_StoresNothing_AndShowsTheStoredTheme()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            using var picker = harness.CreatePicker(TimeSpan.FromSeconds(30));

            harness.Service.ApplyStored();

            // Away to Black and back to the stored line before the delay is over: nothing is left to apply or to store.
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.black");
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");

            Task commit = picker.CommitAsync();

            Assert.IsTrue(commit.IsCompletedSuccessfully);
            Assert.AreEqual(0, harness.Saved.Count);
            Assert.AreEqual("Light", ThemeManager.Current.Name);
        });
    }

    [TestMethod]
    public void ADisposedPicker_StopsFollowingTheService_AndItsPendingPreviewNeverFires()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var picker = harness.CreatePicker(TimeSpan.FromMilliseconds(60));

            harness.Service.ApplyStored();
            picker.SelectedItem = picker.Items.Single(static item => item.Id == "darkui.light");
            picker.Dispose();

            int items = picker.Items.Count;

            harness.Folder.Write("mine.json", Mine);
            harness.Service.Reload();
            PumpFor(TimeSpan.FromMilliseconds(200));

            Assert.AreEqual(items, picker.Items.Count, "no longer follows the catalog");
            Assert.AreEqual("Dark", ThemeManager.Current.Name);
        });
    }

    // A message pump for a test that waits for a timer of the dispatcher.
    private static void PumpUntil(Func<bool> condition, string because)
    {
        DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(5);

        while (!condition())
        {
            if (DateTime.UtcNow > end)
                Assert.Fail($"Timed out waiting for {because}.");

            PumpOnce();
        }
    }

    private static void PumpFor(TimeSpan duration)
    {
        DateTime end = DateTime.UtcNow + duration;

        while (DateTime.UtcNow < end)
            PumpOnce();
    }

    private static void PumpOnce()
    {
        var frame = new DispatcherFrame();

        _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);

        Thread.Sleep(5);
    }

    // A theme service over a temporary themes folder and a bundled folder of its own, with a store that records what is saved.
    private sealed class Harness : IDisposable
    {
        private readonly TempFolder _bundled = new();
        private string? _stored;

        public Harness(string? stored = null, Action<TempFolder>? seed = null, bool shellFollowsTheme = true)
        {
            _stored = stored;
            Folder = new TempFolder();

            _bundled.Write("themes.json", """{ "themes": [ { "id": "sample.night", "label": "Night", "uiTheme": "vs-dark", "path": "night.json", "origin": "Sample Pack" } ] }""");
            _bundled.Write("night.json", NightTheme);

            seed?.Invoke(Folder);

            AppThemeOptions options = new(ThemeSelectionStore.FromDelegates(() => _stored, Save), Folder.Path)
            {
                BundledFolder = _bundled.Path,
                ExtractionFolder = Folder.ExtractionPath,
                ShellFollowsTheme = shellFollowsTheme,
                Debounce = TimeSpan.FromMilliseconds(50)
            };

            Service = new AppThemeService(options, NullLogger<AppThemeService>.Instance);

            // The application applies the stored theme at startup, before any window and so before a picker.
            Service.ApplyStored();
        }

        public TempFolder Folder { get; }

        public AppThemeService Service { get; }

        public List<string> Saved { get; } = [];

        public ThemePickerViewModel CreatePicker(TimeSpan? delay = null, Action<string>? open = null)
            => new(Service, new LocalizationService(), open) { PreviewDelay = delay ?? TimeSpan.Zero };

        public void Dispose()
        {
            Service.Dispose();
            ThemeManager.SetContributor(null);
            ThemeManager.Apply(Theme.Dark);

            Folder.Dispose();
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
