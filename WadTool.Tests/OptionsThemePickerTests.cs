#nullable enable

using DarkUI.WPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombLib.Theming.Wpf;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;
using WadTool.Features.Dialogs.Options;

namespace WadTool.Tests;

/// <summary>
/// The theme picker of the options window (slice W1, R9 plan sections 5 and 8.4): the row sits in the General tab above the brightness, selecting previews
/// and stores nothing, Apply and OK store the id in the configuration, Cancel and closing show the stored theme again, and the brightness row follows
/// the shown theme.
/// </summary>
[TestClass]
[DoNotParallelize]
public class OptionsThemePickerTests
{
    [TestMethod]
    public void TheGeneralTabShowsThePickerRowAboveTheBrightness_AndTheLabelsAreLocalized()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();

            var general = viewModel.Tabs.Single(tab => tab.Header == "General");
            var userInterface = general.Groups.Single(group => group.Header == "User interface");
            var kinds = userInterface.Items.Select(item => item.Kind).ToList();
            var picker = userInterface.Items.Single(item => item.Kind == OptionKind.ThemePicker);

            Assert.AreSame(viewModel.ThemePicker, picker.Picker);
            Assert.AreEqual("Color theme:", picker.Label);
            Assert.AreEqual(kinds.IndexOf(OptionKind.ThemePicker) + 1, userInterface.Items.FindIndex(item => item.ConfigName == nameof(Configuration.UI_FormColor_Brightness)),
                "the brightness row follows the picker row");
            Assert.AreEqual("UI brightness (Dark theme only):", userInterface.Items.Single(item => item.ConfigName == nameof(Configuration.UI_FormColor_Brightness)).Label);
            Assert.AreEqual(1, general.AllItems.Count(item => item.Kind == OptionKind.ThemePicker));

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void SelectingATheme_PreviewsItAndStoresNothing()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();

            Assert.AreEqual("Dark", ThemeManager.Current.Name);

            Select(viewModel, "darkui.light");

            Assert.AreEqual("Light", ThemeManager.Current.Name, "the selection is shown");
            Assert.IsTrue(viewModel.ThemePicker.HasChanges);
            Assert.AreEqual(0, harness.Saved.Count);
            Assert.IsNull(harness.Configuration.UI_ColorTheme);

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void Apply_StoresTheSelectedIdInTheConfiguration_AndTheWindowStaysOpen()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();

            Select(viewModel, "darkui.light");
            viewModel.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            CollectionAssert.AreEqual(new[] { "darkui.light" }, harness.Saved);
            Assert.AreEqual("darkui.light", harness.Configuration.UI_ColorTheme);
            Assert.IsNull(viewModel.DialogResult, "Apply does not close the dialog");
            Assert.IsFalse(viewModel.ThemePicker.HasChanges);

            // A later Cancel shows what Apply stored, not the theme the window opened with.
            Select(viewModel, "darkui.black");

            Assert.AreEqual("Black", ThemeManager.Current.Name);

            viewModel.CancelCommand.Execute(null);
            viewModel.OnClosed();

            Assert.AreEqual(false, viewModel.DialogResult);
            Assert.AreEqual("Light", ThemeManager.Current.Name);
            Assert.AreEqual("darkui.light", harness.Configuration.UI_ColorTheme);
        });
    }

    [TestMethod]
    public void Ok_StoresTheSelectedIdAndClosesTheDialogAccepted_WithoutRevertingIt()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();

            Select(viewModel, "darkui.classic");
            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            viewModel.OnClosed();

            Assert.AreEqual(true, viewModel.DialogResult);
            CollectionAssert.AreEqual(new[] { "darkui.classic" }, harness.Saved);
            Assert.AreEqual("darkui.classic", harness.Configuration.UI_ColorTheme);
            Assert.AreEqual("Classic", ThemeManager.Current.Name, "the chosen theme stays shown after the dialog closed");
        });
    }

    [TestMethod]
    public void Ok_WithoutAChoice_LeavesTheStoredThemeUnset()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();

            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            viewModel.OnClosed();

            Assert.AreEqual(0, harness.Saved.Count);
            Assert.IsNull(harness.Configuration.UI_ColorTheme, "Dark is the default, so it is not written");
            Assert.AreEqual("Dark", ThemeManager.Current.Name);
        });
    }

    [TestMethod]
    public void Cancel_AndClosing_ShowTheStoredThemeAgain()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.black");
            var viewModel = harness.CreateViewModel();

            Assert.AreEqual("darkui.black", viewModel.ThemePicker.SelectedItem?.Id, "the picker opens on the stored theme");

            Select(viewModel, "darkui.light");

            Assert.AreEqual("Light", ThemeManager.Current.Name);

            viewModel.CancelCommand.Execute(null);
            viewModel.OnClosed();

            Assert.AreEqual(false, viewModel.DialogResult);
            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.AreEqual(0, harness.Saved.Count);
            Assert.AreEqual("darkui.black", harness.Configuration.UI_ColorTheme);
        });
    }

    [TestMethod]
    public void TheBrightnessRow_IsEnabledOnDarkOnly_AndTheLabelSaysWhy()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();
            var brightness = viewModel.Tabs.SelectMany(tab => tab.AllItems).Single(item => item.ConfigName == nameof(Configuration.UI_FormColor_Brightness));

            Assert.IsTrue(brightness.IsEnabled);
            StringAssert.Contains(brightness.Label, "Dark theme only");

            Select(viewModel, "darkui.light");

            Assert.IsFalse(brightness.IsEnabled, "Light has no brightness");

            Select(viewModel, "darkui.classic");

            Assert.IsFalse(brightness.IsEnabled, "Classic has no brightness");

            Select(viewModel, "darkui.dark");

            Assert.IsTrue(brightness.IsEnabled);

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void TheBrightnessRow_StartsDisabledWhenTheStoredThemeIsNotDark()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            var viewModel = harness.CreateViewModel();

            Assert.IsFalse(viewModel.Tabs.SelectMany(tab => tab.AllItems).Single(item => item.ConfigName == nameof(Configuration.UI_FormColor_Brightness)).IsEnabled);

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void Apply_AppliesTheBrightnessToDarkAtOnce_WithoutARestart()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();
            var brightness = viewModel.Tabs.SelectMany(tab => tab.AllItems).Single(item => item.ConfigName == nameof(Configuration.UI_FormColor_Brightness));

            brightness.Value = 70.0;
            viewModel.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual(0.7, ThemeManager.DarkBrightness, 1e-6);
            Assert.AreEqual(70.0f, harness.Configuration.UI_FormColor_Brightness);

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void PageDefaults_SelectsDark_AndTheDefaultBrightness()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            var viewModel = harness.CreateViewModel();

            Assert.AreEqual("Light", ThemeManager.Current.Name);

            viewModel.SelectedTab = viewModel.Tabs.Single(tab => tab.Header == "General");
            viewModel.PageDefaultsCommand.Execute(null);
            PumpFor(TimeSpan.FromMilliseconds(400));

            Assert.AreEqual("darkui.dark", viewModel.ThemePicker.SelectedItem?.Id);
            Assert.AreEqual("Dark", ThemeManager.Current.Name, "the default is shown like any selection");
            Assert.AreEqual(0, harness.Saved.Count, "the reset is stored by Apply or OK, not by the reset");

            viewModel.OnClosed();

            Assert.AreEqual("Light", ThemeManager.Current.Name, "closing without Apply shows the stored theme");
        });
    }

    [TestMethod]
    public void TheGizmoTabReset_LeavesThePickerAlone()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            var viewModel = harness.CreateViewModel();

            viewModel.SelectedTab = viewModel.Tabs.Single(tab => tab.Header == "Gizmo");
            viewModel.PageDefaultsCommand.Execute(null);
            PumpFor(TimeSpan.FromMilliseconds(400));

            Assert.AreEqual("darkui.light", viewModel.ThemePicker.SelectedItem?.Id);

            viewModel.OnClosed();
        });
    }

    [TestMethod]
    public void AMissingStoredTheme_IsListedAndStaysStoredUnlessAnotherIsChosen()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("user.gone");
            var viewModel = harness.CreateViewModel();

            Assert.IsTrue(viewModel.ThemePicker.HasIssues, "the missing theme is listed");
            Assert.AreEqual("user.gone", viewModel.ThemePicker.SelectedItem?.Id);

            viewModel.OkCommand.ExecuteAsync(null).GetAwaiter().GetResult();
            viewModel.OnClosed();

            Assert.AreEqual(0, harness.Saved.Count);
            Assert.AreEqual("user.gone", harness.Configuration.UI_ColorTheme, "a fallback never overwrites the stored choice");
        });
    }

    [TestMethod]
    public void TheOptionsWindowLoadsThePickerView_BoundToThePicker()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var viewModel = harness.CreateViewModel();
            var window = new OptionsWindow { DataContext = viewModel };
            var template = (DataTemplate)window.Resources["ThemePickerTemplate"];
            var content = (FrameworkElement)template.LoadContent();

            content.DataContext = viewModel.Tabs.SelectMany(tab => tab.AllItems).Single(item => item.Kind == OptionKind.ThemePicker);

            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            var view = (ThemePickerView)LogicalTree.Descendants(content).First(element => element is ThemePickerView);

            Assert.AreSame(viewModel.ThemePicker, view.DataContext);

            viewModel.OnClosed();
        });
    }

    private static void Select(OptionsWindowViewModel viewModel, string id)
    {
        viewModel.ThemePicker.SelectedItem = viewModel.ThemePicker.Items.Single(item => item.Id == id);

        // The picker waits for its preview delay, so the arrow keys do not swap on every step.
        PumpFor(TimeSpan.FromMilliseconds(400));
    }

    private static void PumpFor(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = time };

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };

        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    /// <summary>A theme service whose store is the configuration, as <c>Program</c> wires it, and the options view model on top of it.</summary>
    private sealed class Harness : IDisposable
    {
        private readonly WadToolClass _tool;
        private readonly AppThemeService _themes;

        public Harness(string? stored = null)
        {
            Assert.IsTrue(Localizer.Instance.LoadLanguage("EN"));

            Configuration = new Configuration { UI_ColorTheme = stored };
            _tool = new WadToolClass(Configuration);

            var store = ThemeSelectionStore.FromDelegates(
                () => Configuration.UI_ColorTheme,
                (id, _) =>
                {
                    Configuration.UI_ColorTheme = id;
                    Saved.Add(id);

                    return ValueTask.CompletedTask;
                });

            _themes = new AppThemeService(ThemingTestHost.CreateOptions() with { Store = store });
            _themes.ApplyStored();
        }

        public Configuration Configuration { get; }

        public List<string> Saved { get; } = [];

        public OptionsWindowViewModel CreateViewModel()
            => new(_tool, localizationService: new LocalizationService(), themes: _themes);

        public void Dispose()
        {
            _themes.Dispose();
            _tool.Dispose();

            ThemeManager.SetContributor(null);
            ThemeManager.DarkBrightness = 1.0;
            ThemeManager.Apply(Theme.Dark);

            // Apply and OK write the configuration beside the test assembly, as they do beside the program.
            string path = Configuration.GetDefaultPath();

            if (File.Exists(path))
                File.Delete(path);
        }
    }
}
