using TombEditor.Settings;
using TombEditor.Tests.Settings.Infrastructure;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Settings;

/// <summary>
/// The write of the values of a dialog into the settings: what changed is written, what is back at its default leaves the file, and what the setting refuses is
/// not written.
/// </summary>
[TestClass]
public sealed class SettingsCommitTests
{
    [TestMethod]
    public async Task ACommit_WritesWhatChanged_AndRemovesWhatIsBackAtTheDefault()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();

        SettingsCommitResult written = await SettingsCommit.WriteAsync(host.Settings,
        [
            new SettingValue(GeneralSettings.UndoDepth, 64),
            new SettingValue(ThemeSettings.Floor, "#336699"),
            new SettingValue(ViewportSettings.ShowPortals, ViewportSettings.ShowPortals.Default)
        ]);

        Assert.IsTrue(written.Result.Succeeded);
        Assert.AreEqual(2, written.Written, "The undo depth and the floor color; the portals are at their default.");
        Assert.AreEqual(64, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual("#336699", host.Settings.Get(ThemeSettings.Floor));
        Assert.IsFalse(host.Settings.IsSet(ViewportSettings.ShowPortals, SettingScopes.User));

        written = await SettingsCommit.WriteAsync(host.Settings, [new SettingValue(GeneralSettings.UndoDepth, GeneralSettings.UndoDepth.Default)]);

        Assert.AreEqual(1, written.Written);
        Assert.IsFalse(host.Settings.IsSet(GeneralSettings.UndoDepth, SettingScopes.User), "A value back at its default leaves the file.");
        Assert.AreEqual(0, (await SettingsCommit.WriteAsync(host.Settings, [new SettingValue(ThemeSettings.Floor, "#336699")])).Written, "A commit with no change writes nothing.");
    }

    [TestMethod]
    public async Task AValueThatTheSettingRefuses_IsNotWritten()
    {
        using var folder = new SettingsFolder();
        using TombEditorSettingsHost host = await folder.StartAsync();

        SettingsCommitResult written = await SettingsCommit.WriteAsync(host.Settings, [new SettingValue(GeneralSettings.UndoDepth, -5), new SettingValue(GeneralSettings.StepHeight, 300)]);

        Assert.AreEqual(1, written.Skipped.Count);
        StringAssert.StartsWith(written.Skipped[0], GeneralSettings.UndoDepth.Id);
        Assert.AreEqual(GeneralSettings.UndoDepth.Default, host.Settings.Get(GeneralSettings.UndoDepth));
        Assert.AreEqual(300, host.Settings.Get(GeneralSettings.StepHeight));
    }
}
