using Microsoft.Extensions.DependencyInjection;
using System.IO;
using TestSupport;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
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

    private static string GetText(LevelPanel panel, Level level)
        => string.Join('|', panel.BuildSceneLabels(level.ExistingRooms.ToArray(), out _).Where(static label => label.Text.Contains("Fog", StringComparison.Ordinal)).Select(static label => label.Text));
}
