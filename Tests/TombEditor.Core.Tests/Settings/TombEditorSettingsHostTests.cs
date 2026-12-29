using System.IO;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

[TestClass]
public sealed class TombEditorSettingsHostTests
{
    [TestMethod]
    public async Task AChange_IsInForceAtOnce_AndTheFileFollows()
    {
        using var folder = new SettingsFolder();

        using (TombEditorSettingsHost host = await folder.StartAsync())
        {
            _ = host.Settings.SetAsync(GeneralSettings.UndoDepth, 33);

            Assert.AreEqual(33, host.Settings.Get(GeneralSettings.UndoDepth), "The value is in force before the file is written.");
            Assert.IsTrue((await host.FlushAsync()).Succeeded);
            StringAssert.Contains(File.ReadAllText(folder.Files.SettingsFile), "33");

            _ = host.Settings.SetAsync(GeneralSettings.UndoDepth, 44);
        }

        // The end of the host writes what waited.
        using TombEditorSettingsHost restarted = await folder.StartAsync();

        Assert.AreEqual(44, restarted.Settings.Get(GeneralSettings.UndoDepth));
    }

    [TestMethod]
    public void OneChangeOfSeveralSettings_IsAnnouncedOnce_AfterTheNoticeOfEachSetting()
    {
        using TombEditorSettingsHost host = TombEditorSettingsHost.CreateInMemory();
        var heard = new List<string>();

        host.Settings.SettingChanged += (_, e) => heard.Add(e.Id);
        host.Changed += (_, e) => heard.Add("batch: " + string.Join(", ", e.Ids));

        _ = host.Settings.SetValuesAsync([new SettingValue(ViewportSettings.ShowPortals, true), new SettingValue(GeneralSettings.UndoDepth, 5)]).Result;
        _ = host.Settings.SetAsync(ViewportSettings.ShowHorizon, true).Result;
        _ = host.Settings.SetAsync(ViewportSettings.ShowHorizon, true).Result;

        CollectionAssert.AreEqual(
            new[] { "editor.undoDepth", "viewport.showPortals", "batch: editor.undoDepth, viewport.showPortals", "viewport.showHorizon", "batch: viewport.showHorizon" },
            heard,
            "A write of a value that is already in force changes nothing and announces nothing.");
    }

    [TestMethod]
    public async Task AReloadAfterAWriteOfTheEditor_ChangesNothingAndAnnouncesNothing()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var batches = new List<IReadOnlyList<string>>();

        await host.Settings.SetAsync(ViewportSettings.ShowHorizon, true);
        Assert.IsTrue((await host.FlushAsync()).Succeeded);
        host.Changed += (_, e) => batches.Add(e.Ids);

        Assert.IsFalse(await host.ReloadAsync(), "The file holds what the editor wrote; reading it again changes no setting.");
        Assert.AreEqual(0, batches.Count);
    }

    [TestMethod]
    public async Task AReloadAfterAnEditOutsideTheEditor_ChangesTheSetting_AndAnnouncesItOnce()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();
        var batches = new List<IReadOnlyList<string>>();

        // Another instance of the editor writes the same files.
        using (TombEditorSettingsHost other = await folder.StartAsync())
        {
            await other.Settings.SetAsync(GeneralSettings.UndoDepth, 44);
            Assert.IsTrue((await other.FlushAsync()).Succeeded);
        }

        host.Changed += (_, e) => batches.Add(e.Ids);

        Assert.IsTrue(await host.ReloadAsync());
        Assert.AreEqual(44, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual(1, batches.Count);
        CollectionAssert.AreEqual(new[] { "editor.undoDepth" }, batches[0].ToArray());
    }

    [TestMethod]
    public async Task TheOptionOfTheGridPaintTool_IsOffAtFirst_AndIsKeptForTheNextStart()
    {
        using var folder = new SettingsFolder();

        using (TombEditorSettingsHost first = await folder.StartAsync())
        {
            Assert.IsFalse(first.Settings.Get(UiStateSettings.GridPaintCountsWallPieces));

            await first.Settings.SetAsync(UiStateSettings.GridPaintCountsWallPieces, true);
            Assert.IsTrue((await first.FlushAsync()).Succeeded);
        }

        using TombEditorSettingsHost second = await folder.StartAsync();

        Assert.IsTrue(second.Settings.Get(UiStateSettings.GridPaintCountsWallPieces));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "The configuration of version 2.0.2")]
    [DataRow(true, DisplayName = "The settings file of an earlier build of 3.0")]
    public async Task TheToolbarStartsWithTheNewButtons_AndAChangeIsKept(bool isEarlierBuild)
    {
        using var folder = new SettingsFolder();

        if (isEarlierBuild)
            File.WriteAllText(folder.Files.StateFile, """{ "version": 1, "state.toolbar.buttons": [ "3D", "extension.Some.Tool.Run", "|", "Undo" ], "state.gridPaint.countWallPieces": true }""");
        else
            folder.PlaceOldConfiguration("AllChanged.xml");

        using (TombEditorSettingsHost first = await folder.StartAsync())
        {
            CollectionAssert.AreEqual(UiStateSettings.ToolbarButtons.Default.ToArray(), first.Settings.Get(UiStateSettings.ToolbarButtons).ToArray());
            Assert.IsTrue(first.Settings.Get(isEarlierBuild ? UiStateSettings.GridPaintCountsWallPieces : ViewportSettings.ShowFps), "The other settings are kept.");

            await first.Settings.SetAsync(UiStateSettings.ToolbarButtons, ["2D", "|", "extension.Some.Tool.Run", "Redo"]);
            Assert.IsTrue((await first.FlushAsync()).Succeeded);
        }

        for (int start = 0; start < 2; start++)
        {
            using TombEditorSettingsHost next = await folder.StartAsync();
            CollectionAssert.AreEqual(new[] { "2D", "|", "extension.Some.Tool.Run", "Redo" }, next.Settings.Get(UiStateSettings.ToolbarButtons).ToArray());
        }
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
}
