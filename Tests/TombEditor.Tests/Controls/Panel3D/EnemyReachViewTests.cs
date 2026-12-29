using System.Numerics;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering.Graphics.Text;
using TombLib.Wad;
using static TombEditor.Tests.Controls.Panel3D.ViewportStage;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>The switch for the floor that an enemy can get to, with the 3D view that shows it.</summary>
[TestClass]
public sealed class EnemyReachViewTests
{
    [TestMethod]
    public void TheCommandSwitchesTheTextOverTheViewAndTheFloor() => WithView(null, (rig, panel, _) =>
    {
        Workspace workspace = rig.Workspace;

        // Without the names of the slots every object is one that nothing is known about.
        CatalogSetup.EnsureLoaded();
        workspace.Document.AnnounceObjectChange(AddEnemy(workspace), ObjectChangeType.Add);
        Assert.AreEqual(0, GetTexts(panel).Length);

        HostedCommands.GetCommand("DrawEnemyReach", workspace.Get<ILevelSessionHost>()).Execute(null);
        Assert.IsTrue(workspace.Settings.GetValue(ViewportSettings.ShowEnemyReach) is true);
        StringAssert.Contains(GetTexts(panel).Single(), "select an enemy");

        // The name of the selected object stays in the first line, and the text about the enemy goes below it.
        workspace.Selection.SelectObject(workspace.Selection.Room!.Objects.OfType<MoveableInstance>().Last());
        WaitForFloor(rig);

        string text = GetTexts(panel).Single();
        StringAssert.StartsWith(text, "Selected Object: ");
        StringAssert.Contains(text.Split('\n')[1], "can get to the marked floor");

        HostedCommands.GetCommand("DrawEnemyReach", workspace.Get<ILevelSessionHost>()).Execute(null);
        Assert.IsFalse(GetTexts(panel).Single().Contains("marked floor"));
    });

    [TestMethod]
    public void TheViewTellsTheServiceWhileSomethingIsDragged() => WithView((workspace, panel, _) =>
    {
        IViewportService viewport = workspace.Get<IViewportService>();
        Room room = workspace.Selection.Room!;

        Assert.IsFalse(viewport.IsGestureRunning);
        Send(panel, LeftDown, 1, At(panel, room, 2, 2));
        Send(panel, MouseMove, 1, At(panel, room, 3, 3));
        Assert.IsTrue(viewport.IsGestureRunning);
        Send(panel, LeftUp, 0, At(panel, room, 3, 3));
        Assert.IsFalse(viewport.IsGestureRunning);
    });

    // The boxes are built on another thread, and what comes back waits for the pump.
    private static void WaitForFloor(SurfaceRig rig)
    {
        IEnemyReachService reach = rig.Workspace.Get<IEnemyReachService>();
        DateTime end = DateTime.UtcNow.AddSeconds(30);

        while (reach.Current.State != EnemyReachState.Shown && DateTime.UtcNow < end)
        {
            _ = rig.Context.RunPending(TimeSpan.FromMilliseconds(50));
            ShownView.Pump();
        }

        Assert.AreEqual(EnemyReachState.Shown, reach.Current.State);
    }

    private static MoveableInstance AddEnemy(Workspace workspace)
    {
        uint slot = workspace.Level.Settings.Engine.Enemies.Movements.First(static entry => entry.Value.Limits is { Habitat: EnemyHabitat.Land }).Key;
        var enemy = new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = new Vector3(2.5f * Level.SectorSizeUnit, 0.0f, 2.5f * Level.SectorSizeUnit) };

        workspace.Selection.Room!.AddObject(workspace.Level, enemy);
        return enemy;
    }

    private static string[] GetTexts(LevelPanel panel)
        => [.. panel.BuildSceneLabels(panel.CollectVisibleRooms(), out _).Where(static label => label.ScreenSpace).Select(static label => label.Text)];
}
