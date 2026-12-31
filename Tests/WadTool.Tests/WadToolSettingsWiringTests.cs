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
/// How the settings reach their readers: a session in memory for a configuration that is given, and the recent files that the load of a wad records. No file of the real user
/// data is read or written.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolSettingsWiringTests
{
    [TestMethod]
    public void ADetachedSessionKeepsTheGivenConfigurationInMemory()
    {
        var configuration = new Configuration { UI_ColorTheme = "darkui.light", MeshEditor_Wireframe = true };
        var settings = WadToolSettingsSession.CreateDetached(configuration);

        Assert.AreSame(configuration, settings.Configuration);

        configuration.MeshEditor_DrawGrid = true;
        settings.Save();

        Assert.IsTrue(settings.Store.Current.MeshEditorDrawGrid);
        Assert.AreEqual("darkui.light", settings.Store.Current.ColorThemeId, "The session started from the configuration that was given.");
        Assert.AreEqual(0, settings.RecentFiles.Count);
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

            scope.Shell.Load(WadArea.Destination, first);
            scope.Shell.Load(WadArea.Destination, second);
            scope.Shell.Load(WadArea.Source, first);

            CollectionAssert.AreEqual(new[] { second, first }, scope.Settings.RecentFiles.ToArray(), "The destination wads are recorded, the newest first; a source wad is not.");

            scope.Shell.Load(WadArea.Destination, first);

            CollectionAssert.AreEqual(new[] { first, second }, scope.Settings.RecentFiles.ToArray(), "A wad that is in the list moves to the top.");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
