using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Tests.Settings;

[TestClass]
public class SettingsSnapshotTests
{
    private static readonly SettingDescriptor<int> s_depth = new("editor.depth", "General", 20, Text("Depth"), Text("The depth."));

    [TestMethod]
    public void TheValueIsMadeOnce_AndAgainAfterASettingChanges()
    {
        var registry = new SettingsRegistry();
        registry.Register([s_depth]);
        using var settings = new SettingsService(registry, new MemorySettingsStore());
        int made = 0;
        using var snapshot = new SettingsSnapshot<string>(settings, read => { made++; return "depth " + read.Get(s_depth); });

        for (int i = 0; i < 10; i++)
            Assert.AreEqual("depth 20", snapshot.Value);

        Assert.AreEqual(1, made);

        _ = settings.SetAsync(s_depth, 7).Result;

        Assert.AreEqual("depth 7", snapshot.Value);
        Assert.AreEqual(2, made);

        snapshot.Dispose();
        _ = settings.SetAsync(s_depth, 8).Result;

        Assert.AreEqual("depth 7", snapshot.Value, "A snapshot that is disposed follows no change.");
    }

    private static LocalizedText Text(string english)
        => new("~Test." + english, english);
}
