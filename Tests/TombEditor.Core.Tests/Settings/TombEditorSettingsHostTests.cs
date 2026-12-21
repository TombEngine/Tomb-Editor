using System.IO;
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
}
