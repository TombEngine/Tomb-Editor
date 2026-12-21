using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using WadTool.Settings;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// How the settings reach the tool: the session that the tool carries, and the recent files that the load of a wad records. No file of the real user data is read or written.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolSettingsWiringTests
{
    [TestMethod]
    public void AToolWithoutAStoreHasASessionInMemory()
    {
        var configuration = new Configuration { UI_ColorTheme = "darkui.light", MeshEditor_Wireframe = true };
        using var workspace = new TestWorkspace();
        var tool = new WadToolClass(configuration, workspace.Workspace);

        Assert.AreSame(configuration, tool.Configuration);
        Assert.AreSame(configuration, tool.Settings.Configuration);

        configuration.MeshEditor_DrawGrid = true;
        tool.Settings.Save();

        Assert.IsTrue(tool.Settings.Store.Current.MeshEditorDrawGrid);
        Assert.AreEqual("darkui.light", tool.Settings.Store.Current.ColorThemeId, "The session started from the configuration that was given.");
        Assert.AreEqual(0, tool.Settings.RecentFiles.Count);
    }

    [TestMethod]
    public void ALoadedWadGoesToTheTopOfTheRecentFilesOfTheSession_AndNotToTheUserSettingsOfTheDotNetFramework()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wadtool-wiring-test-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(folder);

        try
        {
            string first = Path.Combine(folder, "first.wad2");
            string second = Path.Combine(folder, "second.wad2");

            Wad2Writer.SaveToFile(WadFixture.Create(), first);
            Wad2Writer.SaveToFile(WadFixture.CreateSource(), second);

            using var scope = new ToolScope();

            WadActions.LoadWad(scope.Tool, scope.Owner, true, first);
            WadActions.LoadWad(scope.Tool, scope.Owner, true, second);
            WadActions.LoadWad(scope.Tool, scope.Owner, false, first);

            CollectionAssert.AreEqual(new[] { second, first }, scope.Tool.Settings.RecentFiles.ToArray(), "The destination wads are recorded, the newest first; a source wad is not.");

            WadActions.LoadWad(scope.Tool, scope.Owner, true, first);

            CollectionAssert.AreEqual(new[] { first, second }, scope.Tool.Settings.RecentFiles.ToArray(), "A wad that is in the list moves to the top.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheToolSavesItsSettingsThroughTheSessionOfTheStore()
    {
        var store = new InMemoryWadToolSettingsStore(new WadToolSettings { ReferenceProject = "ref.prj2" });
        using var workspace = new TestWorkspace();
        var tool = new WadToolClass(new WadToolSettingsSession(store), workspace.Workspace);

        Assert.AreEqual("ref.prj2", tool.Configuration.Tool_ReferenceProject);

        tool.Configuration.Tool_ReferenceProject = "other.prj2";
        tool.Settings.Save();

        Assert.AreEqual("other.prj2", store.Current.ReferenceProject);
    }
}
