using System.Collections.Generic;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.WPF;
using TombLib.WPF.Services;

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

    private static AppLocalization CreateEnglish()
    {
        var localization = new AppLocalization(AppLocalization.CreateLocalizer(s_folder));

        Assert.IsTrue(localization.LoadLanguage("en"));

        return localization;
    }

    // Its namespace starts with TombLib, so the service scopes its keys to TombLib.Main.
    private sealed class MainWindowViewModel : ObservableObject { }
}
