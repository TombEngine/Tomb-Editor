using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using System.Windows;
using TestSupport;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Fog;
using TombLib.Rendering.Graphics.Text;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>The line at the top of the 3D view that tells the user why the fog may not be the one of the game.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ViewportFogNoteTests
{
    [TestMethod]
    public void TheViewTellsThatTheScriptWasNotFound_InTheLightingModeOnly() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        using LevelPanel panel = ViewportRig.CreatePanel(rig);
        Level level = rig.Workspace.Document.Level;
        level.Settings.GameVersion = TRVersion.Game.TRNG;
        level.Settings.GameExecutableFilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "tomb4.exe");

        rig.Workspace.Modes.SwitchMode(EditorMode.Lighting);
        Assert.AreEqual(string.Empty, GetText(panel, level));

        panel.ShowFogBulbs = true;
        rig.Workspace.Settings.SetAsync(ViewportSettings.ShowFogBulbs, true).Wait();
        ILevelFogReading reading = rig.Provider.GetRequiredService<ICurrent<ILevelFogReading>>().Value;
        UiPump.WaitUntil(() => reading.Fog is not null, "the script to be read");

        StringAssert.Contains(GetText(panel, level), "Fog: the script of the game was not found");

        rig.Workspace.Modes.SwitchMode(EditorMode.Geometry);
        Assert.AreEqual(string.Empty, GetText(panel, level));
    });

    [TestMethod]
    [DataRow(false, DisplayName = "The main window")]
    [DataRow(true, DisplayName = "A 3D view in a window of its own")]
    public void TheScriptIsReadAgainWhenTheUserComesBackToTheWindow(bool isPoppedOut) => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        Window window = isPoppedOut ? PopOut(rig.Window, "view3D") : rig.Window;

        try
        {
            LevelSettings settings = rig.Workspace.Document.Level.Settings;
            settings.GameVersion = TRVersion.Game.TR2X;
            settings.GameDirectory = folder.FullName;
            settings.GameLevelFilePath = "$(GameDirectory)/data/first.tr2";
            rig.Workspace.Settings.SetAsync(ViewportSettings.ShowDistanceFog, true).Wait();
            ILevelFogReading reading = rig.Provider.GetRequiredService<ICurrent<ILevelFogReading>>().Value;
            UiPump.WaitUntil(() => reading.Fog?.Source == LevelFogSource.NoScript, "the missing script");

            Directory.CreateDirectory(Path.Combine(folder.FullName, "cfg"));
            File.WriteAllText(Path.Combine(folder.FullName, "cfg", "gameflow.json5"), """{"levels": [{"path": "first.tr2", "fog_end": 9}]}""");
            typeof(Window).GetMethod("OnActivated", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, [EventArgs.Empty]);

            UiPump.WaitUntil(() => reading.Fog?.Range?.End == 9.0f, "the new script");
        }
        finally
        {
            if (isPoppedOut)
                window.Close();

            folder.Delete(true);
        }
    });

    private static Window PopOut(MainWindow mainWindow, string contentId)
    {
        mainWindow.PopOutEditorDocument(contentId);
        UiPump.Flush();
        return mainWindow.editorDockManager.FloatingWindows.Single();
    }

    private static string GetText(LevelPanel panel, Level level)
        => string.Join('|', panel.BuildSceneLabels(level.ExistingRooms.ToArray(), out _).Where(static label => label.Text.Contains("Fog", StringComparison.Ordinal)).Select(static label => label.Text));
}
