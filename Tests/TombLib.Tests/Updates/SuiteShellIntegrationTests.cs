using TombLib.Updates;

namespace TombLib.Test.Updates;

/// <summary>
/// The hooks change or remove a Start menu shortcut only when it starts a program of their own install folder.
/// </summary>
[TestClass]
public class SuiteShellIntegrationTests
{
    private const string InstallFolder = @"C:\Users\someone\AppData\Local\TombEngine.TombEditor\current";

    [TestMethod]
    [DataRow(@"C:\Users\someone\AppData\Local\TombEngine.TombEditor\current\WadTool.exe", true)]
    [DataRow(@"c:\users\SOMEONE\appdata\local\tombengine.tombeditor\CURRENT\WadTool.exe", true)]
    [DataRow(@"C:\Users\someone\AppData\Local\TombEngine.TombEditor\current-old\WadTool.exe", false)]
    [DataRow(@"C:\Tomb Editor\WadTool.exe", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void AShortcutIsOwn_OnlyWhenItStartsAProgramOfTheInstall(string? target, bool expected)
    {
        Assert.AreEqual(expected, SuiteShellIntegration.IsInFolder(target, InstallFolder));
        Assert.AreEqual(expected, SuiteShellIntegration.IsInFolder(target, InstallFolder + @"\"));
    }
}
