using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
using System.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Test;
using TombLib.WPF;
using TombLib.WPF.Services;
using XamlReader = System.Windows.Markup.XamlReader;

namespace TombLib.Tests;

/// <summary>
/// <see cref="AppLocalization"/>, the adapter of TombLib.WPF over the localizer of the Toolkit: it resolves keys as the suite always has (one component suffix
/// dropped), and the localization service of the view models reads through it.
/// </summary>
[TestClass]
public class AppLocalizationTests
{
    private static string s_folder = string.Empty;

    [ClassInitialize]
    public static void WriteLanguageFiles(TestContext context)
    {
        s_folder = Path.Combine(Path.GetTempPath(), "AppLocalizationTests-" + Path.GetRandomFileName());

        Directory.CreateDirectory(Path.Combine(s_folder, "EN"));
        Directory.CreateDirectory(Path.Combine(s_folder, "DE"));

        File.WriteAllText(Path.Combine(s_folder, "EN", "TombLib.json"), """{ "Main": { "Title": "Main title", "Line": "One\\nTwo" }, "Sample": { "Absolute": "Absolute text", "Count": "{0} items" } }""");
        File.WriteAllText(Path.Combine(s_folder, "DE", "TombLib.json"), """{ "Main": { "Title": "Haupttitel" } }""");
    }

    [ClassCleanup]
    public static void DeleteLanguageFiles()
        => Directory.Delete(s_folder, recursive: true);

    [TestMethod]
    [DataRow("TombLib.MainWindow.Title", "TombLib.Main.Title")]
    [DataRow("TombLib.MainView.Title", "TombLib.Main.Title")]
    [DataRow("TombLib.MainPage.Title", "TombLib.Main.Title")]
    [DataRow("TombLib.MainDialog.Title", "TombLib.Main.Title")]
    [DataRow("~TombLib.MainWindow.Title", "TombLib.Main.Title")]
    [DataRow("TombLib.MainPageView.Title", "TombLib.MainPage.Title")]
    [DataRow("TombLib.Window.Title", "TombLib.Window.Title")]
    [DataRow("TombLib.MainWindow", "TombLib.MainWindow")]
    [DataRow("TombLib.Main.Nested.Window.Title", "TombLib.Main.Nested.Window.Title")]
    public void ResolveKey_DropsOneSuffixOfTheSecondSegment(string key, string expected)
        => Assert.AreEqual(expected, AppLocalization.ResolveKey(key));

    [TestMethod]
    public void TheIndexer_ResolvesTheKeyOfAWindowAndUnescapesTheText()
    {
        AppLocalization localization = CreateEnglish();

        Assert.AreEqual("Main title", localization["TombLib.MainWindow.Title"]);
        Assert.AreEqual("One\nTwo", localization["TombLib.Main.Line"]);
        Assert.AreEqual("Missing", localization["TombLib.Main.Missing"], "A missing key shows its last segment.");
    }

    [TestMethod]
    public void TryGet_TellsAMissingKeyFromAFoundOne()
    {
        AppLocalization localization = CreateEnglish();

        Assert.IsTrue(localization.TryGet("TombLib.MainView.Title", out string? text));
        Assert.AreEqual("Main title", text);
        Assert.IsFalse(localization.TryGet("TombLib.Main.Missing", out text));
        Assert.IsNull(text);
        Assert.IsFalse(localization.TryGet("   ", out _));
    }

    [TestMethod]
    public void ALanguageSwitch_RaisesTheIndexerAndFallsBackToEnglish()
    {
        AppLocalization localization = CreateEnglish();
        var changed = new List<string?>();

        localization.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.IsTrue(localization.LoadLanguage("de"));
        CollectionAssert.Contains(changed, "Item[]");
        Assert.AreEqual("Haupttitel", localization["TombLib.MainWindow.Title"]);
        Assert.AreEqual("One\nTwo", localization["TombLib.Main.Line"], "A text the German file lacks comes from English.");
        Assert.AreEqual("de", localization.LanguageTag);
    }

    [TestMethod]
    public void TheService_ScopesKeysToTheViewModelAndKeepsAbsoluteKeysAbsolute()
    {
        var service = new LocalizationService(CreateEnglish()).WithKeysFor(new MainWindowViewModel());

        Assert.AreEqual("Main title", service["Title"], "The view model of MainWindow reads the scope TombLib.Main.");
        Assert.AreEqual("Absolute text", service["~TombLib.Sample.Absolute"], "A key with ~ is not scoped to the view model.");
        Assert.IsTrue(service.TryGet("~TombLib.Sample.Absolute", out _));
        Assert.AreEqual("3 items", service.Format("~TombLib.Sample.Count", 3));
    }

    [TestMethod]
    public void TheExtension_InXaml_ShowsTheTextOfTheKey()
    {
        StaTest.Run(() =>
        {
            Assert.IsTrue(AppLocalization.Instance.LoadLanguage("en"));

            var block = (TextBlock)XamlReader.Parse(
                """<TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:tomb="clr-namespace:TombLib.WPF;assembly=TombLib.WPF" Text="{tomb:Localize ~Common.Cancel}" />""");

            Assert.AreEqual("Cancel", block.Text);
        });
    }

    [TestMethod]
    public void ABinding_FollowsALanguageSwitch()
    {
        StaTest.Run(() =>
        {
            AppLocalization localization = CreateEnglish();
            var block = new TextBlock();

            block.SetBinding(TextBlock.TextProperty, localization.CreateBinding("TombLib.MainWindow.Title"));

            Assert.AreEqual("Main title", block.Text);
            Assert.IsTrue(localization.LoadLanguage("de"));
            Assert.AreEqual("Haupttitel", block.Text);
        });
    }

    [TestMethod]
    public void ScopeKey_ScopesARelativeKeyByTheRootObjectAndKeepsAnAbsoluteOne()
    {
        var provider = new RootProvider(new MainWindowViewModel());

        Assert.AreEqual("TombLib.MainWindowViewModel.Title", LocalizeExtension.ScopeKey(provider, "Title"));
        Assert.AreEqual("TombLib.Sample.Absolute", LocalizeExtension.ScopeKey(provider, "~TombLib.Sample.Absolute"));
        Assert.AreEqual("Title", LocalizeExtension.ScopeKey(new RootProvider(null), "Title"), "Without a root object the key stays as written.");
        Assert.AreEqual("TombLib.Main.Title", AppLocalization.ResolveKey(LocalizeExtension.ScopeKey(typeof(MainWindow), "Title")));
    }

    private static AppLocalization CreateEnglish()
    {
        var localization = new AppLocalization(AppLocalization.CreateLocalizer(s_folder));

        Assert.IsTrue(localization.LoadLanguage("en"));

        return localization;
    }

    // Its namespace starts with TombLib, so the service scopes its keys to TombLib.Main.
    private sealed class MainWindowViewModel : ObservableObject { }

    // A type named as a window, for the suffix that the lookup drops.
    private sealed class MainWindow { }

    private sealed class RootProvider(object? root) : IServiceProvider, IRootObjectProvider
    {
        public object RootObject => root ?? throw new InvalidOperationException("No root object.");

        public object? GetService(Type serviceType)
            => serviceType == typeof(IRootObjectProvider) && root is not null ? this : null;
    }
}
