using System.Drawing;
using System.IO;
using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The forwarder between the settings and the configuration object that the editor reads, the sync that keeps them in step while the program runs, and the
/// registration of the settings.
/// </summary>
[TestClass]
public sealed class ConfigurationForwarderTests
{
    private static readonly ConfigurationForwarder s_forwarder = new(typeof(LegacyConfigurationShape));

    [TestMethod]
    public async Task ASave_WritesWhatChanged_AndRemovesWhatIsBackAtTheDefault()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var configuration = new LegacyConfigurationShape();
        s_forwarder.Apply(host.Settings, configuration);

        configuration.Editor_UndoDepth = 64;
        configuration.UI_ColorScheme.ColorFloor = new Vector4(0.2f, 0.4f, 0.6f, 1.0f);
        configuration.Window_FormSearch_Size = new Size(700, 400);
        configuration.Window_Layout.ShowStats = false;
        ConfigurationSaveResult saved = await s_forwarder.SaveAsync(host.Settings, configuration);

        Assert.IsTrue(saved.Result.Succeeded);
        Assert.AreEqual(4, saved.Written, "The undo depth, the floor color, the window places and the layout.");
        Assert.AreEqual(64, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual("#336699", host.Settings.Get(ThemeSettings.Floor));
        Assert.AreEqual(new WindowPlacement(null, null, 700, 400, false), host.Settings.Get(UiStateSettings.WindowPlacements)["Search"]);
        Assert.IsFalse(host.Settings.Get(UiStateSettings.CurrentLayout).ShowStats);

        configuration.Editor_UndoDepth = GeneralSettings.UndoDepth.Default;
        saved = await s_forwarder.SaveAsync(host.Settings, configuration);

        Assert.AreEqual(1, saved.Written);
        Assert.IsFalse(host.Settings.IsSet(GeneralSettings.UndoDepth, SettingScopes.User), "A value back at its default leaves the file.");
        Assert.AreEqual(0, (await s_forwarder.SaveAsync(host.Settings, configuration)).Written, "A save with no change writes nothing.");
    }

    [TestMethod]
    public async Task TheColorsOfTheSettings_NeverReachTheSharedDefaultScheme()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("AllChanged.xml");
        using TombEditorSettingsHost host = await folder.StartAsync();
        Vector4 defaultSelection = TombLib.Rendering.ColorScheme.Default.ColorSelection;
        var configuration = new LegacyConfigurationShape();

        Assert.AreSame(TombLib.Rendering.ColorScheme.Default, configuration.UI_ColorScheme, "A new configuration starts with the shared scheme.");

        s_forwarder.Apply(host.Settings, configuration);

        Assert.AreNotSame(TombLib.Rendering.ColorScheme.Default, configuration.UI_ColorScheme);
        Assert.AreEqual(defaultSelection, TombLib.Rendering.ColorScheme.Default.ColorSelection);
        Assert.AreEqual(host.Settings.Get(ThemeSettings.Selection), ColorText.Format(configuration.UI_ColorScheme.ColorSelection));
    }

    [TestMethod]
    public async Task AValueThatTheSettingRefuses_IsNotSaved()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var configuration = new LegacyConfigurationShape { Editor_UndoDepth = -5, Editor_StepHeight = 300 };

        ConfigurationSaveResult saved = await s_forwarder.SaveAsync(host.Settings, configuration);

        Assert.AreEqual(1, saved.Skipped.Count);
        StringAssert.StartsWith(saved.Skipped[0], GeneralSettings.UndoDepth.Id);
        Assert.AreEqual(300, host.Settings.Get(GeneralSettings.StepHeight));
    }

    [TestMethod]
    public async Task TheSync_FillsTheConfiguration_AndAppliesAChangeOfTheFileOnce()
    {
        using var folder = new SettingsFolder();
        folder.PlaceOldConfiguration("Older.xml");
        using TombEditorSettingsHost host = await folder.StartAsync();
        var configuration = new LegacyConfigurationShape();
        var posted = new List<Action>();
        using var sync = new ConfigurationSync(host.Settings, configuration, s_forwarder, posted.Add);
        List<IReadOnlyList<SettingDescriptor>> applied = [];
        sync.Applied += applied.Add;

        Assert.AreEqual(50, configuration.Editor_UndoDepth);
        Assert.IsNull(configuration.UI_ColorTheme, "No theme was chosen.");

        string text = File.ReadAllText(folder.Files.SettingsFile).Replace("\"editor.undoDepth\": 50", "\"editor.undoDepth\": 75", StringComparison.Ordinal);
        Assert.IsTrue(text.Contains("75", StringComparison.Ordinal), "The fixture holds the undo depth: " + text);
        File.WriteAllText(folder.Files.SettingsFile, text);
        await host.Settings.ReloadAsync();
        RunPosted(posted);

        Assert.AreEqual(75, configuration.Editor_UndoDepth);
        Assert.AreEqual(1, applied.Count);
        CollectionAssert.AreEqual(new SettingDescriptor[] { GeneralSettings.UndoDepth }, applied[0].ToList());
    }

    [TestMethod]
    public async Task TheNoticesOfTheOwnSave_DoNotUndoALaterChange()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var configuration = new LegacyConfigurationShape();
        var posted = new List<Action>();
        using var sync = new ConfigurationSync(host.Settings, configuration, s_forwarder, posted.Add);

        configuration.Editor_UndoDepth = 30;
        Assert.IsTrue((await sync.SaveAsync()).Result.Succeeded);

        // The user changes the value again before the notices of the save reach the thread of the user interface.
        configuration.Editor_UndoDepth = 40;

        Assert.AreEqual(1, RunPosted(posted), "The notices wait for one call.");
        Assert.AreEqual(40, configuration.Editor_UndoDepth);
        Assert.AreEqual(30, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.IsTrue((await host.FlushAsync()).Succeeded);
    }

    [TestMethod]
    public async Task AWriteOfSeveralSettings_ReachesTheConfiguration_AsOneChange()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var configuration = new LegacyConfigurationShape();
        var posted = new List<Action>();
        using var sync = new ConfigurationSync(host.Settings, configuration, s_forwarder, posted.Add);
        List<IReadOnlyList<SettingDescriptor>> applied = [];
        sync.Applied += applied.Add;

        await host.Settings.SetValuesAsync(
        [
            new SettingValue(ViewportSettings.FieldOfView, 60.0f),
            new SettingValue(UiStateSettings.ToolbarButtons, new[] { "3D" }),
            new SettingValue(ThemeSettings.Floor, "#336699")
        ]);

        Assert.AreEqual(1, RunPosted(posted), "The notices of one write wait for one call.");
        Assert.AreEqual(60.0f, configuration.Rendering3D_FieldOfView);
        CollectionAssert.AreEqual(new[] { "3D" }, configuration.UI_ToolbarButtons);
        Assert.AreEqual("#336699", ColorText.Format(configuration.UI_ColorScheme.ColorFloor));
        Assert.AreEqual(1, applied.Count, "The editor hears of the whole write once.");
        CollectionAssert.AreEquivalent(new SettingDescriptor[] { ViewportSettings.FieldOfView, UiStateSettings.ToolbarButtons, ThemeSettings.Floor }, applied[0].ToList());
    }

    [TestMethod]
    public async Task TheRegistration_GivesTheSettingsOfTheHost()
    {
        using var folder = new SettingsFolder();
        var services = new ServiceCollection();
        services.AddTombEditorSettings(folder.Files);

        using ServiceProvider provider = services.BuildServiceProvider();
        var host = provider.GetRequiredService<TombEditorSettingsHost>();

        Assert.AreSame(host.Settings, provider.GetRequiredService<ISettings>());
        Assert.AreSame(host.Registry, provider.GetRequiredService<ISettingsRegistry>());
        Assert.AreEqual(folder.Files, host.Files);

        await host.Settings.SetAsync(GeneralSettings.UndoDepth, 33);
        Assert.IsTrue((await host.FlushAsync()).Succeeded);
        Assert.IsTrue(File.ReadAllText(folder.Files.SettingsFile).Contains("33", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task AHostThatTheProgramStarted_IsNotReplaced()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost started = await folder.StartAsync();
        var services = new ServiceCollection();
        services.AddSingleton(started);
        services.AddTombEditorSettings();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.AreSame(started.Settings, provider.GetRequiredService<ISettings>());
    }

    // Runs what the sync asked to run later, as the thread of the user interface does once the notices are raised, and gives how many calls there were.
    private static int RunPosted(List<Action> posted)
    {
        Action[] actions = [.. posted];

        foreach (Action action in actions)
            action();

        return actions.Length;
    }
}
