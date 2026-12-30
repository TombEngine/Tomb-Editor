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
    public void TheCommandSwitchesTheFloorAndTheTextInTheLabelOfTheSelectedEnemy() => WithView(null, (rig, panel, _) =>
    {
        Workspace workspace = rig.Workspace;

        // Without the names of the slots every object is one that nothing is known about.
        CatalogSetup.EnsureLoaded();
        panel.ShowMoveables = true;

        MoveableInstance enemy = AddEnemy(workspace);
        Room room = enemy.Room;

        workspace.Document.AnnounceObjectChange(enemy, ObjectChangeType.Add);
        workspace.Selection.SelectObject(enemy);

        string[] corner = GetCornerTexts(panel, room);
        string label = GetObjectLabel(panel, room);

        HostedCommands.GetCommand("DrawEnemyReach", workspace.Get<ILevelSessionHost>()).Execute(null);
        Assert.IsTrue(workspace.Settings.GetValue(ViewportSettings.ShowEnemyReach) is true);
        WaitForFloor(rig);

        // The text follows what the label said before, and the corner of the view says nothing about it.
        StringAssert.StartsWith(GetObjectLabel(panel, room), label.TrimEnd() + "\nCan get to the marked floor");
        CollectionAssert.AreEqual(corner, GetCornerTexts(panel, room));
        Assert.IsTrue(GetObjectLabel(panel, room).Split('\n').All(static line => line.Length <= 60), "The label starts at the enemy, so long lines would leave the view.");

        // The floor stays when something else is selected, the text does not.
        workspace.Selection.SelectObject(null);
        Assert.AreEqual(enemy, workspace.Get<IEnemyReachService>().Current.Enemy);
        Assert.IsFalse(GetAllTexts(panel, room).Any(static text => text.Contains("marked floor")));

        workspace.Selection.SelectObject(enemy);
        WaitForFloor(rig);
        StringAssert.Contains(GetObjectLabel(panel, room), "marked floor");

        HostedCommands.GetCommand("DrawEnemyReach", workspace.Get<ILevelSessionHost>()).Execute(null);
        Assert.AreEqual(label, GetObjectLabel(panel, room));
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

    private static string[] GetCornerTexts(LevelPanel panel, Room room)
        => [.. GetLabels(panel, room).Where(static label => label.ScreenSpace).Select(static label => label.Text)];

    private static string GetObjectLabel(LevelPanel panel, Room room)
        => GetLabels(panel, room).Single(static label => !label.ScreenSpace).Text;

    private static string[] GetAllTexts(LevelPanel panel, Room room)
        => [.. GetLabels(panel, room).Select(static label => label.Text)];

    private static IEnumerable<TextLabel> GetLabels(LevelPanel panel, Room room)
        => panel.BuildSceneLabels([room], out _);
}
