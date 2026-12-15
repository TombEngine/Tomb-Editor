#nullable enable

using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Services;
using SoundTool.Settings;
using SoundTool.ViewModels;
using SoundTool.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using TestSupport;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services;
using TombLib.WPF.Theming;

namespace SoundTool.Tests;

/// <summary>
/// The theme of the Options window (R9 plan, slice S1 and section 8.4; F43): the setting in the configuration, the picker that previews, Apply and OK
/// that store the choice, and Cancel and closing that show the stored theme again. The brightness row is gone; a stored brightness of 75 percent or less on
/// Dark becomes Black once.
/// </summary>
[TestClass]
[DoNotParallelize]
public class OptionsThemeTests
{
    [TestMethod]
    public void TheOldXmlConfiguration_StillHoldsTheOptionalChoice_ForTheMigration()
    {
        Assert.IsNull(new Configuration().UI_ColorTheme, "No choice was made, so the default (Dark) is not stored.");
        StringAssert.DoesNotMatch(Save(new Configuration()), new Regex("UI_ColorTheme"));

        var configuration = new Configuration { UI_ColorTheme = "darkui.black" };
        string saved = Save(configuration);

        StringAssert.Contains(saved, "<UI_ColorTheme>darkui.black</UI_ColorTheme>");

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(saved.TrimStart('\ufeff')));

        Assert.AreEqual("darkui.black", new Configuration().Load<Configuration>(stream).UI_ColorTheme);
    }

    [TestMethod]
    public void TheStoreReadsAndWritesTheSettings_AndWritesTheFileOnce()
    {
        var settings = new MemorySoundToolSettings(new SoundToolSettings { ColorThemeId = "darkui.light" });
        var store = ConfigurationThemeStore.Create(settings);

        Assert.AreEqual("darkui.light", store.Load());

        store.SaveAsync("darkui.classic").AsTask().GetAwaiter().GetResult();

        Assert.AreEqual("darkui.classic", settings.Current.ColorThemeId);
        Assert.AreEqual(1, settings.Updates);
    }

    [TestMethod]
    public void TheApplicationStartsOnTheStoredTheme()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.black");

            Assert.AreEqual("Black", ThemeManager.Current.Name);
            Assert.AreEqual(0, harness.Saves, "Starting writes nothing.");
        });
    }

    [TestMethod]
    public void TheWindowGetsAPicker_ThatPreviewsAndSavesNothing()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var options = harness.CreateOptions();

            Assert.AreEqual("darkui.dark", options.ThemePicker.SelectedItem?.Id);
            Assert.AreEqual("Dark", ThemeManager.Current.Name);

            options.ThemePicker.SelectedItem = options.ThemePicker.Items.Single(item => item.Id == "darkui.light");

            Assert.AreEqual("Light", ThemeManager.Current.Name, "Selecting previews at once.");
            Assert.AreEqual(0, harness.Saves);
            Assert.IsNull(harness.Settings.Current.ColorThemeId);
            Assert.IsNull(harness.Applied, "A preview is not an Apply.");

            options.OnClosed();
        });
    }

    [TestMethod]
    public void ApplyStoresTheChoiceAndRaisesApplied_AndTheWindowStaysOpen()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var options = harness.CreateOptions();

            options.ThemePicker.SelectedItem = options.ThemePicker.Items.Single(item => item.Id == "darkui.light");
            options.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual("darkui.light", harness.Settings.Current.ColorThemeId);
            Assert.AreEqual(1, harness.Saves);
            Assert.AreSame(options, harness.Applied);
            Assert.IsNull(options.DialogResult);
            Assert.AreEqual("Light", ThemeManager.Current.Name);

            // Cancel after Apply keeps what Apply stored.
            options.OnClosed();

            Assert.AreEqual("Light", ThemeManager.Current.Name);
            Assert.AreEqual("darkui.light", harness.Settings.Current.ColorThemeId);
        });
    }

    [TestMethod]
    public void OkStoresTheChoiceAndClosesTheDialog()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var options = harness.CreateOptions();

            options.ThemePicker.SelectedItem = options.ThemePicker.Items.Single(item => item.Id == "darkui.classic");
            options.AcceptCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            Assert.AreEqual("darkui.classic", harness.Settings.Current.ColorThemeId);
            Assert.AreEqual(true, options.DialogResult);
            Assert.AreSame(options, harness.Applied);

            options.OnClosed();

            Assert.AreEqual("Classic", ThemeManager.Current.Name, "Closing after OK shows the stored theme, which is the chosen one.");
        });
    }

    [TestMethod]
    public void CancelOrClosingShowsTheStoredThemeAgain_AndStoresNothing()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            var options = harness.CreateOptions();

            options.ThemePicker.SelectedItem = options.ThemePicker.Items.Single(item => item.Id == "darkui.black");

            Assert.AreEqual("Black", ThemeManager.Current.Name);

            options.OnClosed();

            Assert.AreEqual("Light", ThemeManager.Current.Name);
            Assert.AreEqual("darkui.light", harness.Settings.Current.ColorThemeId);
            Assert.AreEqual(0, harness.Saves);
            Assert.IsNull(harness.Applied);
        });
    }

    [TestMethod]
    public void TheViewShowsThePickerFirst_ThenAllowMultipleInstances_AndNoBrightness()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness();
            var options = harness.CreateOptions();
            var view = new OptionsWindow { DataContext = options };

            view.Measure(new Size(524.0, 400.0));
            view.Arrange(new Rect(0.0, 0.0, 524.0, 400.0));
            Flush();

            var picker = FindDescendants<ThemePickerView>(view).Single();
            var checkBoxes = FindDescendants<CheckBox>(view).Except(FindDescendants<CheckBox>(picker)).ToArray();
            var multipleInstances = checkBoxes.Single(box => box.GetBindingExpression(ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == "AllowMultipleInstances");
            var agentBridge = checkBoxes.Single(box => box.GetBindingExpression(ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == "AgentBridgeEnabled");

            Assert.AreSame(options.ThemePicker, picker.DataContext);
            Assert.IsTrue(multipleInstances.TranslatePoint(default, view).Y > picker.TranslatePoint(default, view).Y, "the picker comes first");
            Assert.IsTrue(agentBridge.TranslatePoint(default, view).Y > multipleInstances.TranslatePoint(default, view).Y, "the agent bridge comes after it");
            Assert.IsFalse(options.AgentBridgeEnabled, "The bridge is off by default.");
            Assert.AreEqual(0, FindDescendants<NumericUpDown>(view).Count(), "no brightness box");

            options.OnClosed();
        });
    }

    [TestMethod]
    public void SetPageToDefaultSelectsDark()
    {
        StaUiThread.Run(() =>
        {
            using var harness = new Harness("darkui.light");
            var options = harness.CreateOptions();

            options.AllowMultipleInstances = true;
            options.AgentBridgeEnabled = true;
            options.ResetPageCommand.Execute(null);

            Assert.AreEqual("darkui.dark", options.ThemePicker.SelectedItem?.Id);
            Assert.IsFalse(options.AllowMultipleInstances);
            Assert.IsFalse(options.AgentBridgeEnabled, "Setting the page to default turns the bridge off.");
            Assert.AreEqual(0, harness.Saves, "Resetting previews; Apply stores.");

            options.OnClosed();

            Assert.AreEqual("Light", ThemeManager.Current.Name);
        });
    }

    [TestMethod]
    [DataRow(null, "60", "darkui.black")]
    [DataRow(null, "90", null)]
    [DataRow("darkui.dark", "75", "darkui.black")]
    [DataRow("darkui.classic", "50", "darkui.classic")]
    public void TheLegacyBrightness_DimmedDarkStartsBlack_AndApplyWritesNoBrightness(string? storedId, string brightness, string? expectedId)
    {
        var theme = storedId is null ? string.Empty : $"<UI_ColorTheme>{storedId}</UI_ColorTheme>";
        string xml = $"<?xml version=\"1.0\" encoding=\"utf-8\"?><Configuration>{theme}<UI_FormColor_Brightness>{brightness}</UI_FormColor_Brightness></Configuration>";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var configuration = new Configuration().Load<Configuration>(stream);

        configuration.MigrateLegacyBrightness();

        Assert.AreEqual(expectedId, configuration.UI_ColorTheme);
        StringAssert.DoesNotMatch(Save(configuration), new Regex("UI_FormColor_Brightness"));
    }

    private static string Save(Configuration configuration)
    {
        using var stream = new MemoryStream();

        configuration.Save(stream);

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match)
                yield return match;

            foreach (var descendant in FindDescendants<T>(child))
                yield return descendant;
        }
    }

    // A theme service over a configuration, as Program creates it, with the file write counted instead of done.
    private sealed class Harness : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "soundtool-theme-test-" + Guid.NewGuid().ToString("N"));

        public Harness(string? stored = null)
        {
            Settings = new MemorySoundToolSettings(new SoundToolSettings { ColorThemeId = stored });

            var options = new AppThemeOptions(ConfigurationThemeStore.Create(Settings), _folder)
            {
                Debounce = TimeSpan.FromMilliseconds(20)
            };

            Service = new AppThemeService(options);
            Service.ApplyStored();
        }

        public MemorySoundToolSettings Settings { get; }

        public AppThemeService Service { get; }

        public int Saves => Settings.Updates;

        public OptionsViewModel? Applied { get; private set; }

        public OptionsViewModel CreateOptions()
        {
            var picker = new ThemePickerViewModel(Service, new LocalizationService()) { PreviewDelay = TimeSpan.Zero };
            var options = new OptionsViewModel(Settings.Current, picker);

            options.Applied += (sender, _) => Applied = sender as OptionsViewModel;

            return options;
        }

        public void Dispose()
        {
            Service.Dispose();
            ThemeManager.SetContributor(null);
            ThemeManager.Apply(Theme.Dark);

            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
    }
}
