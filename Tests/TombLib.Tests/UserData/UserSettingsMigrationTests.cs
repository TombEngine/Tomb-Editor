using TombLib.WPF;

namespace TombLib.Test.UserData;

/// <summary>
/// The user settings of .NET (the recent files of the tools) are kept per version and per install folder, so a new version or install copies the
/// newest earlier file of its executable.
/// </summary>
[TestClass]
public class UserSettingsMigrationTests
{
    private string _company = string.Empty;

    [TestInitialize]
    public void CreateScratch()
        => _company = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"UserSettings-{Guid.NewGuid():N}", "Tomb_Engine_Team")).FullName;

    [TestCleanup]
    public void DeleteScratch()
    {
        string? scratch = Path.GetDirectoryName(_company);

        if (scratch is not null && Directory.Exists(scratch))
            Directory.Delete(scratch, recursive: true);
    }

    [TestMethod]
    public void ANewVersion_CopiesTheNewestFileOfAnEarlierVersionOrInstall()
    {
        string older = WriteConfig(@"TombEditor.exe_Url_nsis\2.0.0.0\user.config", "old install", DateTime.UtcNow.AddDays(-2));
        string newer = WriteConfig(@"TombEditor.exe_Url_velopack\2.1.5.0\user.config", "last version", DateTime.UtcNow.AddDays(-1));
        _ = WriteConfig(@"WadTool.exe_Url_velopack\2.1.9.0\user.config", "another tool", DateTime.UtcNow);
        string current = Path.Combine(_company, @"TombEditor.exe_Url_velopack\2.1.6.0\user.config");

        Assert.AreEqual(newer, UserSettingsMigration.FindLatest(current, "TombEditor.exe"));
        Assert.IsTrue(UserSettingsMigration.CopyLatestWhenMissing(current, "TombEditor.exe"));
        Assert.AreEqual("last version", File.ReadAllText(current));
        Assert.IsTrue(File.Exists(older), "The earlier files stay.");
    }

    [TestMethod]
    public void AVersionThatHasItsFile_CopiesNothing()
    {
        _ = WriteConfig(@"TombEditor.exe_Url_a\2.1.5.0\user.config", "earlier", DateTime.UtcNow.AddDays(-1));
        string current = WriteConfig(@"TombEditor.exe_Url_a\2.1.6.0\user.config", "mine", DateTime.UtcNow.AddDays(-3));

        Assert.IsFalse(UserSettingsMigration.CopyLatestWhenMissing(current, "TombEditor.exe"));
        Assert.AreEqual("mine", File.ReadAllText(current));
    }

    [TestMethod]
    public void NoEarlierFile_CopiesNothing()
    {
        string current = Path.Combine(_company, @"TombEditor.exe_Url_a\2.1.6.0\user.config");

        Assert.IsFalse(UserSettingsMigration.CopyLatestWhenMissing(current, "TombEditor.exe"));
        Assert.IsFalse(File.Exists(current));
    }

    private string WriteConfig(string relativePath, string text, DateTime writeTimeUtc)
    {
        string path = Path.Combine(_company, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? _company);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, writeTimeUtc);

        return path;
    }
}
