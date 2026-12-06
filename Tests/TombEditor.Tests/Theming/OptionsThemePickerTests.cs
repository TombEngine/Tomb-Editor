using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Moq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Features.Dialogs.Options;
using TombLib.LevelData;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombEditor.Tests.Theming;

/// <summary>
/// The theme picker in the options window (R9 plan, sections 5 and 8.4): the "User interface" tab opens with it, selecting a theme previews it and stores
/// nothing, Apply and OK store the id in the configuration, Cancel and closing show the stored theme again, and the brightness row is for the Dark theme only.
/// </summary>
[TestClass]
[DoNotParallelize]
public class OptionsThemePickerTests
{
    private const string BrightnessProperty = "UI_FormColor_Brightness";

    [TestCleanup]
    public void RestoreDark()
        => StaUiThread.Run(() =>
        {
            ThemeManager.DarkBrightness = 1.0;
            ThemeManager.Apply(Theme.Dark);
        });

    [TestMethod]
    public void TheUserInterfaceTabOpensWithThePickerAsItsFirstGroup()
    {
        Run((_, _, window) =>
        {
            OptionTab tab = window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.ConfigName == BrightnessProperty));
            OptionItem first = tab.Groups[0].Items.Single();

            Assert.AreEqual(OptionKind.ThemePicker, first.Kind);
            Assert.AreEqual("Theme", tab.Groups[0].Header);
            Assert.AreEqual("Color theme:", first.Label);
            Assert.AreEqual(1, window.Tabs.SelectMany(candidate => candidate.AllItems).Count(item => item.Kind == OptionKind.ThemePicker), "one picker in the window");
            Assert.AreEqual("Color scheme", tab.Groups.Single(group => group.Items.Any(item => item.ConfigName == BrightnessProperty)).Header, "the Color scheme group stays");
        });
    }

    [TestMethod]
    public void TheViewShowsThePickerOnTheUserInterfaceTabWithTheStoredThemeSelected()
    {
        Run(
            (_, _, window) =>
            {
                window.SelectedTab = window.Tabs.Single(candidate => candidate.AllItems.Any(item => item.ConfigName == BrightnessProperty));

                var view = new OptionsWindow { DataContext = window };
                var host = Host(view);

                try
                {
                    ThemePickerView picker = Descendants<ThemePickerView>(view).Single();
                    ComboBox combo = Descendants<ComboBox>(picker).Single();

                    Assert.AreSame(window.ThemePicker, picker.DataContext);
                    Assert.AreEqual("darkui.light", ((ThemePickerItem)combo.SelectedItem).Id);

                    // The brightness row is greyed out, as Light is the selected theme.
                    NumericUpDown brightness = Descendants<NumericUpDown>(view).Single(box => box.DataContext is OptionItem { ConfigName: BrightnessProperty });

                    Assert.IsFalse(brightness.IsEnabled);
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
        Run((configuration, themes, window) =>
        {
            Assert.AreEqual("Dark", ThemeManager.Current.Name);

            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.light");
            Pump();

            Assert.AreEqual("Light", ThemeManager.Current.Name, "the selection is shown");
            Assert.IsNull(configuration.UI_ColorTheme, "nothing is stored");
            Assert.IsTrue(string.IsNullOrEmpty(themes.StoredId), "the service stores nothing");
        });
    }

    [TestMethod]
    public void ApplyStoresTheIdInTheConfigurationAndKeepsTheWindowOpen()
    {
        Run((configuration, themes, window) =>
        {
            bool closed = false;

            window.CloseRequested += (_, _) => closed = true;
            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
            Pump();

            Execute(window.ApplyCommand);

            Assert.AreEqual("darkui.black", configuration.UI_ColorTheme);
            Assert.AreEqual("darkui.black", themes.StoredId);
            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.IsFalse(closed);
        });
    }

    [TestMethod]
    public void OkStoresTheIdAndClosesAndTheClosingWindowKeepsTheStoredTheme()
    {
        Run((configuration, _, window) =>
        {
            bool? accepted = null;

            window.CloseRequested += (_, e) => accepted = e.Result;
            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.classic");
            Pump();

            Execute(window.OkCommand);

            Assert.AreEqual("darkui.classic", configuration.UI_ColorTheme);
            Assert.AreEqual(true, accepted);

            window.Dispose();

            Assert.AreEqual("Classic", ThemeManager.Current.Name, "closing after OK reverts nothing");
        });
    }

    [TestMethod]
    public void CancelShowsTheStoredThemeAgainAndStoresNothing()
    {
        Run(
            (configuration, _, window) =>
            {
                bool? accepted = null;

                window.CloseRequested += (_, e) => accepted = e.Result;
                window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.black");
                Pump();

                Assert.AreEqual("Black", ThemeManager.Current.Name);

                window.CancelCommand.Execute(null);

                Assert.AreEqual("Light", ThemeManager.Current.Name, "the stored theme is back");
                Assert.AreEqual("darkui.light", configuration.UI_ColorTheme);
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
    public void TheBrightnessRowIsEnabledOnDarkOnlyAndApplyChangesTheDarkBrightnessLive()
    {
        Run((configuration, _, window) =>
        {
            OptionItem brightness = window.Tabs.SelectMany(tab => tab.AllItems).Single(item => item.ConfigName == BrightnessProperty);

            Assert.IsTrue(brightness.IsEnabled, "Dark is shown");

            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.light");

            Assert.IsFalse(brightness.IsEnabled, "Light is selected");

            window.ThemePicker.SelectedItem = window.ThemePicker.Items.Single(item => item.Id == "darkui.dark");

            Assert.IsTrue(brightness.IsEnabled, "Dark is selected again");

            brightness.Value = 70.0;
            Execute(window.ApplyCommand);

            Assert.AreEqual(70.0f, configuration.UI_FormColor_Brightness);
            Assert.AreEqual(0.7, ThemeManager.DarkBrightness, 0.0001);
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

    private static void Run(Action<Configuration, AppThemeService, OptionsWindowViewModel> test, string? storedId = null)
        => StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var configuration = new Configuration { UI_ColorTheme = storedId };

            // The store is the configuration property, as in Program.cs.
            var store = ThemeSelectionStore.FromDelegates(
                () => configuration.UI_ColorTheme,
                (id, _) =>
                {
                    configuration.UI_ColorTheme = id;

                    return ValueTask.CompletedTask;
                });

            using var themes = new AppThemeService(new AppThemeOptions(store, Path.Combine(Path.GetTempPath(), "tomb-options-theme-" + Guid.NewGuid().ToString("N")))
            {
                Debounce = TimeSpan.FromMilliseconds(20)
            });

            themes.ApplyStored();

            using var editor = new Editor(new ImmediateSynchronizationContext(), configuration, Level.CreateSimpleLevel());

            var previous = Editor.Instance;
            Editor.Instance = editor;

            try
            {
                using var window = new OptionsWindowViewModel(editor, new Mock<IColorPickerService>().Object, new LocalizationService(), themes);

                test(configuration, themes, window);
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
