using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The theme service (slice B4, R9 plan section 8.1): selection and persistence, the one apply, the contributors and the live edit of the
/// applied file. The tests run on the one UI thread of the test project; the service gets a store, a read delegate and a debounce of its
/// own, so nothing here depends on the clock or the disk of the machine beyond a temporary folder.
/// </summary>
[TestClass]
public class AppThemeServiceTests
{
    private const string Midnight = """
        {
          "name": "Midnight",
          "type": "dark",
          "colors": { "sideBar.background": "#102030", "editor.foreground": "#CCCCFF" }
        }
        """;

    private const string Surface = "Color_Surface";
    private const string Probe = "ServiceProbe";

    // Catalog and persistence

    [TestMethod]
    public void TheCatalog_ListsTheBuiltInThemesFirst_InTheOrderOfBuiltInThemes()
    {
        using var harness = new Harness();

        string[] first = [.. harness.Service.Catalog.Entries.Take(BuiltInThemes.All.Count).Select(static entry => entry.Id)];

        CollectionAssert.AreEqual(BuiltInThemes.All.Select(static theme => theme.Id).ToArray(), first);
        Assert.IsTrue(harness.Service.Catalog.Entries.Take(BuiltInThemes.All.Count).All(static entry => entry.Source == ThemeSource.BuiltIn && entry.BuiltIn is not null));
        Assert.AreEqual(harness.Folder.Path, harness.Service.UserFolder);
        Assert.IsTrue(harness.Service.ShellFollowsTheme);
    }

    [TestMethod]
    public void AnEmptyStore_AppliesDark_ReadsNoFile_AndStoresNothing()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            ThemeManager.Apply(Theme.Black);
            harness.Service.ApplyStored();

            Assert.AreEqual(BuiltInThemes.Dark.Id, harness.Service.Current.Id);
            Assert.AreEqual(string.Empty, harness.Service.StoredId);
            Assert.IsFalse(harness.Service.IsStoredMissing);
            Assert.AreEqual("Dark", ThemeManager.Current.Name);
        });

        Assert.AreEqual(0, harness.Reads.Count, "no catalog read for a built-in theme");
        Assert.AreEqual(0, harness.Saved.Count);
    }

    [TestMethod]
    public void AStoredBuiltInId_AppliesFromTheTokenTable_WithoutACatalogReadOrCodeKitOrTheDefaults()
    {
        using var harness = new Harness("darkui.light");

        StaUiThread.Run(() =>
        {
            int accessBefore = VsCodeColorDefaults.AccessCount;

            harness.Service.ApplyStored();

            Assert.AreEqual(accessBefore, VsCodeColorDefaults.AccessCount, "the token table, not the VS Code defaults");
            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
            Assert.IsTrue(ThemeManager.Current.IsBuiltIn);
            Assert.AreEqual(Theme.Light, ThemeManager.Current.BaseTheme);
        });

        Assert.AreEqual(0, harness.Reads.Count, "no catalog read");
        Assert.AreEqual(0, harness.Service.BuiltInParseCount, "CodeKit parsed nothing");
    }

    [TestMethod]
    public void AStoredBuiltInId_ComparesWithoutRegardToCase()
    {
        using var harness = new Harness("DarkUI.Black");

        StaUiThread.Run(harness.Service.ApplyStored);

        Assert.AreEqual("darkui.black", harness.Service.Current.Id);
        Assert.AreEqual("DarkUI.Black", harness.Service.StoredId, "the store's own text is kept");
        Assert.IsFalse(harness.Service.IsStoredMissing);
    }

    [TestMethod]
    public void Preview_NeverSaves_AndApplyStoredTakesTheStoredThemeBack()
    {
        using var harness = new Harness("darkui.light");

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.Preview("darkui.black");
            harness.Service.Preview("darkui.classic");

            Assert.AreEqual("darkui.classic", harness.Service.Current.Id);
            Assert.AreEqual(Theme.WinRoomEdit, ThemeManager.Current.BaseTheme);
            Assert.AreEqual("darkui.light", harness.Service.StoredId);

            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.light", harness.Service.Current.Id);
        });

        Assert.AreEqual(0, harness.Saved.Count, "a preview is never stored");
    }

    [TestMethod]
    public void SelectAsync_AppliesAndSavesOnce_AndTheStoreHoldsTheId()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.SelectAsync("darkui.black").GetAwaiter().GetResult();

            Assert.AreEqual("darkui.black", harness.Service.Current.Id);
            Assert.AreEqual("darkui.black", harness.Service.StoredId);
            Assert.AreEqual(Theme.Black, ThemeManager.Current.BaseTheme);
        });

        CollectionAssert.AreEqual(new[] { "darkui.black" }, harness.Saved);
        Assert.AreEqual("darkui.black", harness.Stored);
    }

    [TestMethod]
    public void AnIdThatIsNotInTheCatalog_IsRefused_NothingIsAppliedOrSaved()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            Assert.ThrowsException<ArgumentException>(() => harness.Service.Preview("user.gone"));
            Assert.ThrowsException<ArgumentException>(() => harness.Service.SelectAsync("user.gone").GetAwaiter().GetResult());
            Assert.AreEqual("darkui.dark", harness.Service.Current.Id);
        });

        Assert.AreEqual(0, harness.Saved.Count);
    }

    [TestMethod]
    public void AFailingSave_IsReported_TheThemeStaysAppliedAndTheStoredIdIsUnchanged()
    {
        using var harness = new Harness("darkui.light") { SaveFails = true };

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            Assert.ThrowsException<IOException>(() => harness.Service.SelectAsync("darkui.black").GetAwaiter().GetResult());
            Assert.AreEqual("darkui.black", harness.Service.Current.Id);
            Assert.AreEqual("darkui.light", harness.Service.StoredId);
        });
    }

    [TestMethod]
    public void AMissingStoredId_AppliesDark_KeepsTheId_AndAppliesTheThemeWhenALaterReadFindsIt()
    {
        using var harness = new Harness("user.midnight");

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            Assert.AreEqual("darkui.dark", harness.Service.Current.Id);
            Assert.AreEqual("user.midnight", harness.Service.StoredId, "the id of the missing theme is kept");
            Assert.IsTrue(harness.Service.IsStoredMissing);
            Assert.AreEqual("Dark", ThemeManager.Current.Name);
            Assert.IsTrue(harness.Logger.Warnings >= 1, "the fallback is logged");

            harness.Folder.Write("midnight.json", Midnight);
            harness.Service.Reload();

            Assert.IsFalse(harness.Service.IsStoredMissing);
            Assert.AreEqual("user.midnight", harness.Service.Current.Id);
            Assert.AreEqual("Midnight", ThemeManager.Current.Name);
        });

        Assert.AreEqual(0, harness.Saved.Count, "the fallback and the return of the theme never write the settings");
    }

    [TestMethod]
    public void WhileTheStoredThemeIsMissing_APreviewIsNotReplacedWhenTheCatalogChanges()
    {
        using var harness = new Harness("user.midnight");

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.Preview("darkui.light");

            harness.Folder.Write("midnight.json", Midnight);
            harness.Service.Reload();

            Assert.AreEqual("darkui.light", harness.Service.Current.Id, "the user is looking at a preview");
            Assert.IsTrue(harness.Service.IsStoredMissing);

            harness.Service.ApplyStored();

            Assert.AreEqual("user.midnight", harness.Service.Current.Id, "the way back from the preview finds the theme");
            Assert.IsFalse(harness.Service.IsStoredMissing);
        });
    }

    // Apply once

    [TestMethod]
    public void SelectingAUserTheme_IsOneReplaceAndOneDefinitionChange_AndReadsNoFile()
    {
        using var harness = new Harness();

        harness.Folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            _ = harness.Service.Catalog;

            int readsAfterCatalog = harness.Reads.Count;
            int definitionChanges = 0;
            Action<ThemeDefinition> onChanged = _ => definitionChanges++;

            ThemeManager.ThemeDefinitionChanged += onChanged;

            try
            {
                List<NotifyCollectionChangedAction> changes = Observe(() => harness.Service.Preview("user.midnight"));

                CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes);
                Assert.AreEqual(1, definitionChanges);
                Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), ThemeManager.Current.Colors[Surface]);

                harness.Service.Preview("darkui.light");
                harness.Service.Preview("user.midnight");

                Assert.AreEqual(readsAfterCatalog, harness.Reads.Count, "no file is read at apply time");
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= onChanged;
            }
        });
    }

    [TestMethod]
    public void AUserThemeIsResolvedOncePerStampOfItsFile_AndItsSectionProblemsAreLoggedOnce()
    {
        using var harness = new Harness();

        harness.Folder.Write("sloppy.json", """{ "name": "Sloppy", "type": "dark", "darkui": { "textRendering": "sharp" } }""");

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.Preview("user.sloppy");

            ThemeDefinition first = ThemeManager.Current;

            harness.Service.Preview("darkui.dark");
            harness.Service.Preview("user.sloppy");

            Assert.AreSame(first, ThemeManager.Current, "the definition is kept");
            Assert.AreEqual(1, harness.Logger.Warnings, "one warning for the bad text rendering");
            Assert.IsTrue(harness.Service.Catalog.Issues.Any(static issue => issue.File.EndsWith("sloppy.json", StringComparison.Ordinal)), "and the catalog lists it");
        });
    }

    [TestMethod]
    public void AContributorAddedOffTheUiThread_IsAppliedOnTheUiThread_WithoutThrowing()
    {
        using var harness = new Harness();

        StaUiThread.Run(harness.Service.ApplyStored);

        int? appliedOnThread = null;
        int uiThread = 0;

        StaUiThread.Run(() => uiThread = Environment.CurrentManagedThreadId);

        IDisposable registration = Task.Run(() => harness.Service.AddContributor(new Contributor(100, _ => appliedOnThread = Environment.CurrentManagedThreadId))).GetAwaiter().GetResult();

        // The queued apply runs before a later item of lower priority.
        StaUiThread.Run(() => Application.Current.Dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle));

        Assert.AreEqual(uiThread, appliedOnThread, "the contributor ran in a reapply on the UI thread");

        Task.Run(registration.Dispose).GetAwaiter().GetResult();
        StaUiThread.Run(() => Application.Current.Dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle));
    }

    [TestMethod]
    public void DarkOriginal_IsResolvedFromItsFile_AndItsContributionHasItsEntry()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            ThemeCatalogEntry? seen = null;

            using IDisposable registration = harness.Service.AddContributor(new Contributor(100, contribution => seen = contribution.Entry));

            harness.Service.Preview("darkui.dark-original");

            Assert.AreEqual("Dark (Original)", ThemeManager.Current.Name);
            Assert.IsFalse(ThemeManager.Current.IsBuiltIn, "a resolved file");
            Assert.AreEqual("darkui.dark-original", seen?.Id);
            Assert.AreEqual(0, harness.Service.BuiltInParseCount);
        });
    }

    [TestMethod]
    public void ABuiltInSelection_ParsesTheFileWithCodeKit_OnlyWhenAContributorAsksForTheCodeTheme()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            using IDisposable quiet = harness.Service.AddContributor(new Contributor(100, static _ => { }));

            harness.Service.Preview("darkui.light");
            harness.Service.Preview("darkui.black");

            Assert.AreEqual(0, harness.Service.BuiltInParseCount, "a contributor that does not ask costs nothing");

            ThemeContribution? kept = null;

            using IDisposable asking = harness.Service.AddContributor(new Contributor(200, contribution => kept = contribution));

            harness.Service.Preview("darkui.light");

            Assert.IsNotNull(kept);
            Assert.AreEqual(0, harness.Service.BuiltInParseCount, "the contribution is lazy");
            Assert.IsNotNull(kept.CodeTheme);
            Assert.IsNotNull(kept.EditorColors);
            Assert.AreEqual(1, harness.Service.BuiltInParseCount);
            Assert.IsTrue(kept.EditorColors.ContainsKey("EditorSurfaceBackground"));

            _ = harness.Service.GetCodeTheme(harness.Service.Current);

            Assert.AreEqual(1, harness.Service.BuiltInParseCount, "parsed once");
        });
    }

    [TestMethod]
    public void TheCodeThemeOfAFileEntry_IsTheOneTheCatalogRead()
    {
        using var harness = new Harness();

        harness.Folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            ThemeCatalogEntry entry = harness.Service.Catalog.Find("user.midnight").Required();

            Assert.AreSame(entry.Loaded.Required().Theme, harness.Service.GetCodeTheme(entry));
            Assert.IsNotNull(harness.Service.GetEditorColors(entry));
            Assert.AreEqual(0, harness.Service.BuiltInParseCount);
        });
    }

    // Contributors

    [TestMethod]
    public void TheContributors_RunByOrder_AndALaterWriteOfTheSameKeyWins()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            List<string> ran = [];

            using IDisposable late = harness.Service.AddContributor(new Contributor(300, contribution => Write(contribution, ran, "300")));
            using IDisposable first = harness.Service.AddContributor(new Contributor(100, contribution => Write(contribution, ran, "100")));
            using IDisposable tieA = harness.Service.AddContributor(new Contributor(200, contribution => Write(contribution, ran, "200a")));
            using IDisposable tieB = harness.Service.AddContributor(new Contributor(200, contribution => Write(contribution, ran, "200b")));

            ran.Clear();
            harness.Service.Preview("darkui.light");

            CollectionAssert.AreEqual(new[] { "100", "200a", "200b", "300" }, ran, "by order, and by registration among equals");
            Assert.AreEqual("300", Application.Current.Resources[Probe]);
        });
    }

    [TestMethod]
    public void AContributorThatThrows_IsLoggedAndSkipped_TheOthersStillRunAndTheThemeIsApplied()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            using IDisposable failing = harness.Service.AddContributor(new Contributor(100, static _ => throw new InvalidOperationException("boom")));
            using IDisposable writing = harness.Service.AddContributor(new Contributor(200, static contribution => contribution.Resources[Probe] = "written"));

            harness.Service.Preview("darkui.black");

            Assert.AreEqual("darkui.black", harness.Service.Current.Id);
            Assert.AreEqual(Theme.Black, ThemeManager.Current.BaseTheme);
            Assert.AreEqual("written", Application.Current.Resources[Probe]);
            Assert.IsTrue(harness.Logger.Errors >= 1, "the failure is logged");
        });
    }

    [TestMethod]
    public void AddContributor_AndItsDisposal_ReapplyTheTheme_OnceEach()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            int calls = 0;
            IDisposable? registration = null;

            List<NotifyCollectionChangedAction> added = Observe(() => registration = harness.Service.AddContributor(new Contributor(100, contribution =>
            {
                calls++;
                contribution.Resources[Probe] = "here";
            })));

            Assert.AreEqual(1, calls);
            CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, added);
            Assert.AreEqual("here", Application.Current.Resources[Probe]);

            List<NotifyCollectionChangedAction> removed = Observe(registration.Required().Dispose);

            Assert.AreEqual(1, calls, "the removed contributor does not run again");
            CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, removed);
            Assert.IsFalse(Application.Current.Resources.Contains(Probe));

            registration.Required().Dispose();
        });
    }

    [TestMethod]
    public void AddContributor_BeforeAnyThemeIsApplied_AppliesNothing()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            int calls = 0;

            List<NotifyCollectionChangedAction> changes = Observe(() => harness.Service.AddContributor(new Contributor(100, _ => calls++)).Dispose());

            Assert.AreEqual(0, changes.Count, "the startup swap is the first one");
            Assert.AreEqual(0, calls);
        });
    }

    [TestMethod]
    public void ATheme_AppliedPastTheService_StillRunsTheContributors_WithTheEntryOfItsPalette()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            List<string?> entries = [];

            using IDisposable registration = harness.Service.AddContributor(new Contributor(100, contribution => entries.Add(contribution.Entry?.Id)));

            entries.Clear();

            ThemeManager.Apply(BuiltInThemes.Light);
            ThemeManager.Apply(Theme.WinRoomEdit);
            ThemeManager.Apply(ThemeResolver.Resolve("Elsewhere", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), new Dictionary<string, Color>()));

            CollectionAssert.AreEqual(new string?[] { "darkui.light", "darkui.classic", null }, entries);
            Assert.AreEqual("darkui.dark", harness.Service.Current.Id, "the service reports what it applied itself");
        });
    }

    [TestMethod]
    public void ReapplyOfAFileTheme_KeepsItsEntry()
    {
        using var harness = new Harness();

        harness.Folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            ThemeCatalogEntry? seen = null;

            using IDisposable registration = harness.Service.AddContributor(new Contributor(100, contribution => seen = contribution.Entry));

            harness.Service.Preview("user.midnight");
            seen = null;
            harness.Service.Reapply();

            Assert.AreEqual("user.midnight", seen?.Id);
            Assert.IsNotNull(seen?.Loaded);
        });
    }

    [TestMethod]
    public void NoContributor_OverwritesAKeyOfThePalette_EveryKeyIsTheBuildersInstance()
    {
        using var harness = new Harness();

        harness.Folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            Dictionary<object, object?> before = [];
            List<string> changed = [];

            using IDisposable first = harness.Service.AddContributor(new Contributor(int.MinValue, contribution =>
            {
                before.Clear();

                foreach (object key in contribution.Resources.Keys)
                    before[key] = contribution.Resources[key];
            }));

            using IDisposable middle = harness.Service.AddContributor(new Contributor(200, static contribution => contribution.Resources["ServiceOwnKey"] = Brushes.Red));

            using IDisposable last = harness.Service.AddContributor(new Contributor(int.MaxValue, contribution =>
            {
                foreach ((object key, object? value) in before)
                {
                    if (!ReferenceEquals(contribution.Resources[key], value))
                        changed.Add(key.ToString() ?? string.Empty);
                }
            }));

            foreach (string id in new[] { "darkui.dark", "darkui.light", "darkui.classic", "user.midnight" })
            {
                changed.Clear();
                harness.Service.Preview(id);

                Assert.IsTrue(before.Count > 300, "the palette has its colours, brushes and aliases: " + before.Count);
                Assert.AreEqual(0, changed.Count, id + " was changed: " + string.Join(", ", changed));
                Assert.IsTrue(Application.Current.Resources.Contains("ServiceOwnKey"));
            }
        });
    }

    [TestMethod]
    public void Dispose_GivesTheContributorSlotBack_AndAThemeAppliedLaterRunsNoContributor()
    {
        var harness = new Harness();
        int calls = 0;

        StaUiThread.Run(() =>
        {
            harness.Service.AddContributor(new Contributor(100, _ => calls++));
            harness.Service.ApplyStored();

            Assert.AreEqual(1, calls);

            harness.Service.Dispose();
            harness.Service.Dispose();

            ThemeManager.Apply(Theme.Light);

            Assert.AreEqual(1, calls, "the slot is empty");
            Assert.ThrowsException<ObjectDisposedException>(() => harness.Service.Preview("darkui.black"));
        });

        harness.Dispose();
    }

    [TestMethod]
    public void ASecondService_TakesTheSlot_AndTheFirstOnesDisposalLeavesItAlone()
    {
        using var first = new Harness();
        using var second = new Harness();

        StaUiThread.Run(() =>
        {
            int calls = 0;

            second.Service.AddContributor(new Contributor(100, _ => calls++));
            first.Service.Dispose();

            ThemeManager.Apply(Theme.Dark);

            Assert.AreEqual(1, calls, "the second service still owns the slot");
            Assert.IsTrue(second.Logger.Warnings >= 1, "the takeover is logged");
        });
    }

    // Live edit and the watcher

    [TestMethod]
    public void RewritingTheAppliedFile_ReappliesItOnce_AfterTheDebounce()
    {
        using var harness = new Harness("user.midnight");
        string file = Path.Combine(harness.Folder.Path, "midnight.json");

        harness.Folder.Write("midnight.json", Midnight);

        int definitionChanges = 0;
        int catalogChanges = 0;
        int currentChanges = 0;
        var merged = new List<NotifyCollectionChangedAction>();
        Action<ThemeDefinition> onChanged = _ => Interlocked.Increment(ref definitionChanges);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();
            harness.Service.CatalogChanged += (_, _) => Interlocked.Increment(ref catalogChanges);
            harness.Service.CurrentChanged += (_, _) => Interlocked.Increment(ref currentChanges);
            harness.Service.StartWatching();

            Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), ThemeManager.Current.Colors[Surface]);

            ThemeManager.ThemeDefinitionChanged += onChanged;
            ((INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries).CollectionChanged += (_, e) => merged.Add(e.Action);
        });

        try
        {
            File.WriteAllText(file, Midnight.Replace("#102030", "#203040", StringComparison.Ordinal));
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddSeconds(5));

            Assert.IsTrue(WaitFor(() => Volatile.Read(ref definitionChanges) >= 1), "the edit is applied");

            // Anything that was going to happen twice has happened by now (the debounce is 50 ms).
            Thread.Sleep(600);

            Assert.AreEqual(1, Volatile.Read(ref definitionChanges), "one apply for the edit");
            Assert.AreEqual(1, merged.Count(static action => action == NotifyCollectionChangedAction.Replace), "one replace");
            Assert.AreEqual(1, Volatile.Read(ref catalogChanges), "one read of the folder");
            Assert.AreEqual(1, Volatile.Read(ref currentChanges), "the entry changed with its file");

            StaUiThread.Run(() => Assert.AreEqual(Color.FromRgb(0x20, 0x30, 0x40), ThemeManager.Current.Colors[Surface]));
        }
        finally
        {
            StaUiThread.Run(() => ThemeManager.ThemeDefinitionChanged -= onChanged);
        }
    }

    [TestMethod]
    public void ATheme_ThatIsNotApplied_IsNotReappliedWhenTheFolderChanges()
    {
        using var harness = new Harness();

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            int definitionChanges = 0;
            int catalogChanges = 0;
            Action<ThemeDefinition> onChanged = _ => definitionChanges++;

            harness.Service.CatalogChanged += (_, _) => catalogChanges++;
            ThemeManager.ThemeDefinitionChanged += onChanged;

            try
            {
                harness.Folder.Write("midnight.json", Midnight);
                harness.Service.Reload();

                Assert.AreEqual(1, catalogChanges);
                Assert.AreEqual(0, definitionChanges, "the applied theme is a built-in one");
                Assert.IsNotNull(harness.Service.Catalog.Find("user.midnight"));
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= onChanged;
            }
        });
    }

    [TestMethod]
    public void AnAppliedFile_ThatChangesNothingInItself_IsNotReapplied_WhenAnotherFileIsDropped()
    {
        using var harness = new Harness("user.midnight");

        harness.Folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            harness.Service.ApplyStored();

            int definitionChanges = 0;
            Action<ThemeDefinition> onChanged = _ => definitionChanges++;

            ThemeManager.ThemeDefinitionChanged += onChanged;

            try
            {
                harness.Folder.Write("other.json", Midnight.Replace("Midnight", "Other", StringComparison.Ordinal));
                harness.Service.Reload();

                Assert.AreEqual(0, definitionChanges, "the file of the applied theme has the stamp that it had");
                Assert.IsNotNull(harness.Service.Catalog.Find("user.other"));
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= onChanged;
            }
        });
    }

    private static void Write(ThemeContribution contribution, List<string> ran, string value)
    {
        ran.Add(value);
        contribution.Resources[Probe] = value;
    }

    private static List<NotifyCollectionChangedAction> Observe(Action action)
    {
        List<NotifyCollectionChangedAction> changes = [];
        var merged = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;

        void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
            => changes.Add(e.Action);

        merged.CollectionChanged += OnChanged;

        try
        {
            action();
        }
        finally
        {
            merged.CollectionChanged -= OnChanged;
        }

        return changes;
    }

    private static bool WaitFor(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        while (!condition())
        {
            if (DateTime.UtcNow > end)
                return false;

            Thread.Sleep(10);
        }

        return true;
    }

    private sealed class Contributor(int order, Action<ThemeContribution> contribute) : IThemeContributor
    {
        public int Order { get; } = order;

        public void Contribute(ThemeContribution contribution)
            => contribute(contribution);
    }

    // A service with a store, a counting read delegate and a short debounce of its own, and a folder that it watches.
    private sealed class Harness : IDisposable
    {
        public Harness(string? stored = null)
        {
            Stored = stored;
            Folder = new TempFolder();
            Logger = new RecordingLogger();

            AppThemeOptions options = new(
                ThemeSelectionStore.FromDelegates(() => Stored, Save),
                Folder.Path)
            {
                ExtractionFolder = Folder.ExtractionPath,
                Debounce = TimeSpan.FromMilliseconds(50)
            };

            Service = new AppThemeService(options, Logger, new ThemeFileLoader(Logger, Read));
        }

        public TempFolder Folder { get; }

        public RecordingLogger Logger { get; }

        public AppThemeService Service { get; }

        public string? Stored { get; private set; }

        public List<string> Saved { get; } = [];

        public List<string> Reads { get; } = [];

        public bool SaveFails { get; set; }

        public void Dispose()
        {
            StaUiThread.Run(() =>
            {
                Service.Dispose();
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            });

            Folder.Dispose();
        }

        private string Read(string path)
        {
            lock (Reads)
                Reads.Add(path);

            return File.ReadAllText(path);
        }

        private ValueTask Save(string id, CancellationToken cancellationToken)
        {
            if (SaveFails)
                throw new IOException("The settings file is locked.");

            Saved.Add(id);
            Stored = id;

            return ValueTask.CompletedTask;
        }
    }
}
