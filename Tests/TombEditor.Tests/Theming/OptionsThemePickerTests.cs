using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF;
using Moq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Features.Dialogs.Options;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombEditor.Tests.Theming;

/// <summary>
/// The theme picker in the options window: the "User interface" tab opens with it, selecting a theme previews it and stores
/// nothing, Apply and OK store the id in the settings, Cancel and closing show the stored theme again. The view color scheme has a tab of its own.
/// </summary>
[TestClass]
[DoNotParallelize]
public class OptionsThemePickerTests
{
    [TestCleanup]
    public void RestoreDark()
        => StaUiThread.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheUserInterfaceTabHoldsTheThemeAndGeneralGroupsOnly_WithThePickerFirst()
    {
        Run((_, _, window) =>
        {
            OptionTab tab = window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.Kind == OptionKind.ThemePicker));
            OptionItem first = tab.Groups[0].Items.Single();

            Assert.AreEqual("User interface", tab.Header);
            Assert.AreEqual(OptionKind.ThemePicker, first.Kind);
            CollectionAssert.AreEqual(new[] { "Theme", "General" }, tab.Groups.Select(static group => group.Header).ToArray());
            Assert.AreEqual("Theme:", first.Label);
            Assert.AreEqual(1, window.Tabs.SelectMany(candidate => candidate.AllItems).Count(item => item.Kind == OptionKind.ThemePicker), "one picker in the window");
        });
    }

    [TestMethod]
    public void TheViewColorsTabFollowsTheUserInterfaceTab_WithThePresetAndTheSchemeColorsInOrder()
    {
        Run((_, _, window) =>
        {
            int userInterface = window.Tabs.IndexOf(window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.Kind == OptionKind.ThemePicker)));
            OptionTab tab = window.Tabs[userInterface + 1];
            OptionGroup group = tab.Groups.Single();

            Assert.AreEqual("View colors", tab.Header);
            Assert.AreEqual("Color scheme", group.Header);
            Assert.AreEqual(OptionKind.ColorSchemePreset, group.Items[0].Kind);

            int map2D = group.Items.FindIndex(static item => item.Setting == ThemeSettings.Map2D);
            OptionItem[] colors = [.. group.Items.Skip(1).Where((_, index) => index != map2D - 1)];

            // The colors of the view in the order of the scheme, after the preset.
            CollectionAssert.AreEqual(ThemeSettings.ViewColors.Select(static color => (SettingDescriptor)color.Descriptor).ToArray(), colors.Select(static item => item.Setting).ToArray());
            Assert.IsTrue(colors.All(static item => item.Kind == OptionKind.Color));
            Assert.AreEqual(map2D + 1, group.Items.FindIndex(static item => item.Setting == ThemeSettings.Background2D), "The look of the map stands over its background.");
        });
    }

    [TestMethod]
    public void TheViewShowsThePickerOnTheUserInterfaceTabWithTheStoredThemeSelected()
    {
        Run(
            (_, _, window) =>
            {
                window.SelectedTab = window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.Kind == OptionKind.ThemePicker));

                var view = new OptionsWindow { DataContext = window };
                var host = Host(view);

                try
                {
                    ThemePickerView picker = Descendants<ThemePickerView>(view).Single();
                    ComboBox combo = Descendants<ComboBox>(picker).Single();

                    Assert.AreSame(window.ThemePicker, picker.DataContext);
                    Assert.AreEqual("darkui.light", ((ThemePickerItem)combo.SelectedItem).Id);
                }
                finally
                {
                    host.Close();
                }
            },
            storedId: "darkui.light");
    }

    [TestMethod]
    public void SelectingAThemePreviewsItAndStoresNothing()
    {
        Run((settings, themes, window) =>
        {
            Assert.AreEqual("Dark", ThemeManager.Current.Name);

            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.light");
            Pump();

            Assert.AreEqual("Light", ThemeManager.Current.Name, "the selection is shown");
            Assert.AreEqual(string.Empty, settings.Get(ThemeSettings.ColorTheme), "nothing is stored");
            Assert.IsTrue(string.IsNullOrEmpty(themes.StoredId), "the service stores nothing");
        });
    }

    [TestMethod]
    public void ApplyStoresTheIdInTheSettingsAndKeepsTheWindowOpen()
    {
        Run((settings, themes, window) =>
        {
            bool closed = false;

            window.CloseRequested += (_, _) => closed = true;
            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
            Pump();

            Execute(window.ApplyCommand);

            Assert.AreEqual("darkui.black", settings.Get(ThemeSettings.ColorTheme));
            Assert.AreEqual("darkui.black", themes.StoredId);
            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.IsFalse(closed);
        });
    }

    [TestMethod]
    public void OkStoresTheIdAndClosesAndTheClosingWindowKeepsTheStoredTheme()
    {
        Run((settings, _, window) =>
        {
            bool? accepted = null;

            window.CloseRequested += (_, e) => accepted = e.Result;
            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.classic");
            Pump();

            Execute(window.OkCommand);

            Assert.AreEqual("darkui.classic", settings.Get(ThemeSettings.ColorTheme));
            Assert.AreEqual(true, accepted);

            window.Dispose();

            Assert.AreEqual("Classic", ThemeManager.Current.Name, "closing after OK reverts nothing");
        });
    }

    [TestMethod]
    public void CancelShowsTheStoredThemeAgainAndStoresNothing()
    {
        Run(
            (settings, _, window) =>
            {
                bool? accepted = null;

                window.CloseRequested += (_, e) => accepted = e.Result;
                window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
                Pump();

                Assert.AreEqual("Black", ThemeManager.Current.Name);

                window.CancelCommand.Execute(null);

                Assert.AreEqual("Light", ThemeManager.Current.Name, "the stored theme is back");
                Assert.AreEqual("darkui.light", settings.Get(ThemeSettings.ColorTheme));
                Assert.AreEqual(false, accepted);
                Assert.AreEqual("darkui.light", window.ThemePicker.SelectedItem?.Id);
            },
            storedId: "darkui.light");
    }

    [TestMethod]
    public void ClosingTheWindowWithoutAChoiceShowsTheStoredThemeAgain()
    {
        Run(
            (_, _, window) =>
            {
                window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
                Pump();

                Assert.AreEqual("Black", ThemeManager.Current.Name);

                window.Dispose();

                Assert.AreEqual("Light", ThemeManager.Current.Name);
            },
            storedId: "darkui.light");
    }

    [TestMethod]
    public void TheDefaultsOfTheViewColorsTab_ResetTheSchemeAndLeaveTheThemeAlone()
    {
        Run(
            (_, _, window) =>
            {
                int userInterface = window.Tabs.IndexOf(window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.Kind == OptionKind.ThemePicker)));
                OptionItem selection = window.Tabs[userInterface + 1].AllItems.Single(item => item.Setting == ThemeSettings.Selection);

                window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
                selection.Value = Color.FromRgb(1, 2, 3);
                window.SelectedTab = window.Tabs[userInterface + 1];

                window.PageDefaultsCommand.Execute(null);

                Assert.AreEqual("darkui.black", window.ThemePicker.SelectedItem?.Id, "the theme is not on this tab");
                Assert.AreNotEqual(Color.FromRgb(1, 2, 3), selection.Value, "the scheme is");

                // The defaults of the User interface tab select Dark and leave the view colors alone.
                selection.Value = Color.FromRgb(1, 2, 3);
                window.SelectedTab = window.Tabs[userInterface];
                window.PageDefaultsCommand.Execute(null);

                Assert.AreEqual("darkui.dark", window.ThemePicker.SelectedItem?.Id);
                Assert.AreEqual(Color.FromRgb(1, 2, 3), selection.Value);
            },
            storedId: "darkui.light");
    }

    [TestMethod]
    public void TheLookOfTheMap_IsFoundBySearchAndStoredByApply()
    {
        Run((settings, _, window) =>
        {
            OptionItem look = window.Tabs.SelectMany(static tab => tab.AllItems).Single(static item => item.Setting == ThemeSettings.Map2D);

            Assert.AreEqual("2D map colors:", look.Label);
            CollectionAssert.AreEqual(new[] { "Match the theme", "Classic (light)" }, look.Items?.ToArray());
            Assert.AreEqual("Match the theme", look.Value);

            window.SearchText = "2d map colors";
            Assert.IsTrue(look.IsVisible);

            look.Value = "Classic (light)";
            Execute(window.ApplyCommand);
            Assert.AreEqual(Map2DColors.Classic, settings.Get(ThemeSettings.Map2D));

            window.SelectedTab = window.Tabs.Single(tab => tab.AllItems.Contains(look));
            window.PageDefaultsCommand.Execute(null);
            Execute(window.ApplyCommand);
            Assert.AreEqual(Map2DColors.MatchTheme, settings.Get(ThemeSettings.Map2D));
        });
    }

    [TestMethod]
    public void TheDefaultsOfTheTabSelectTheDefaultTheme()
    {
        Run(
            (_, _, window) =>
            {
                window.SelectedTab = window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.Kind == OptionKind.ThemePicker));

                window.PageDefaultsCommand.Execute(null);

                Assert.AreEqual("darkui.dark", window.ThemePicker.SelectedItem?.Id);

                // Another tab leaves the picker alone.
                window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
                window.SelectedTab = window.Tabs.First(candidate => candidate.AllItems.All(item => item.Kind != OptionKind.ThemePicker));
                window.PageDefaultsCommand.Execute(null);

                Assert.AreEqual("darkui.black", window.ThemePicker.SelectedItem?.Id);
            },
            storedId: "darkui.light");
    }

    private static void Run(Action<ISettings, AppThemeService, OptionsWindowViewModel> test, string? storedId = null)
        => StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            ISettings settings = TestSettings.Create();

            if (storedId is not null)
                settings.SetAsync(ThemeSettings.ColorTheme, storedId).Wait();

            // The store is the setting of the theme, as in Program.cs.
            var store = ThemeSelectionStore.FromDelegates(
                () => settings.Get(ThemeSettings.ColorTheme) is { Length: > 0 } id ? id : null,
                (id, _) => new ValueTask(settings.SetAsync(ThemeSettings.ColorTheme, id ?? string.Empty)));

            using var themes = new AppThemeService(new AppThemeOptions(store, Path.Combine(Path.GetTempPath(), "tomb-options-theme-" + Guid.NewGuid().ToString("N")))
            {
                Debounce = TimeSpan.FromMilliseconds(20)
            });

            themes.ApplyStored();

            using var editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel());

            var previous = Editor.Instance;
            Editor.Instance = editor;

            try
            {
                using var window = editor.MakeWindow<OptionsWindowViewModel>(new Mock<IColorPickerService>().Object, new LocalizationService(), themes);

                test(settings, themes, window);
            }
            finally
            {
                Editor.Instance = previous;
            }
        });

    // A command of the window runs to its end; the store and the apply are awaited on the dispatcher of the test.
    private static void Execute(IAsyncRelayCommand command)
    {
        var task = command.ExecuteAsync(null);
        var frame = new DispatcherFrame();

        _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.FromCurrentSynchronizationContext());

        if (!task.IsCompleted)
            Dispatcher.PushFrame(frame);

        task.GetAwaiter().GetResult();
    }

    // The picker previews after its delay, which the dispatcher has to run.
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };

        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static Window Host(FrameworkElement content)
    {
        var window = new Window { Content = content, Width = 642, Height = 605 };

        content.Measure(new Size(642, 605));
        content.Arrange(new Rect(0, 0, 642, 605));
        content.UpdateLayout();

        return window;
    }

    private static List<T> Descendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        var found = new List<T>();

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                found.Add(match);

            found.AddRange(Descendants<T>(child));
        }

        return found;
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
