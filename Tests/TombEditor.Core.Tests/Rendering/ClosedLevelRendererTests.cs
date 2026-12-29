using System.Runtime.CompilerServices;
using TestSupport;
using TombEditor.Pathfinding;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombEditor.Tests.Rendering;

/// <summary>The renderer of the 3D view stays while levels come and go. It lets go of a level when it is told so, and does not wait for the frame that draws the next one, which a hidden view never gets.</summary>
[TestClass]
public sealed class ClosedLevelRendererTests
{
    private const uint MoveableId = 1;

    [TestMethod]
    [DataRow(false, DisplayName = "A rectangle was selected")]
    [DataRow(true, DisplayName = "A shape was selected")]
    public void TheRendererLetsGoOfTheLevelThatWasClosed(bool selectsShape)
    {
        CatalogSetup.EnsureLoaded();

        var device = new RecordingDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        WeakReference closed = DrawLevel(device, renderer, selectsShape);

        renderer.InvalidateAllRooms();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(closed.IsAlive);
    }

    // No local of the test may hold the level, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DrawLevel(RecordingDevice device, LevelRenderer renderer, bool selectsShape)
    {
        var level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        var wad = new Wad2 { GameVersion = level.Settings.GameVersion };
        var moveable = new WadMoveable(new WadMoveableId(MoveableId));
        moveable.Bones.Add(new WadBone { Mesh = new WadMesh() });
        wad.Moveables.Add(moveable.Id, moveable);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        room.AddObject(level, new MoveableInstance { WadObjectId = moveable.Id, Position = room.GetLocalCenter() });
        room.BuildGeometry();

        RectangleInt2[] selected = selectsShape ? [new(1, 1, 2, 2), new(4, 4, 5, 5)] : [new(1, 1, 2, 2)];
        var camera = new ArcBallCamera(room.WorldPos + room.GetLocalCenter(), 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10.0f, 100000.0f, 1.0f);

        var scene = new RenderScene(level, camera, new System.Drawing.Size(64, 64), camera.GetViewProjectionMatrix(64.0f, 64.0f), room, SectorRegion.FromRectangles(selected), default, default,
            new SectorColoringInfo(new ColorScheme()), false, false, false, false, true, true, true, true, true, false, true, EditorMode.FaceEdit, 10.0f, showVolumes: true, enemyReach: CreateReach(room));

        renderer.RenderFrame(device, scene, [room]);

        return new WeakReference(level);
    }

    private static EnemyReachPicture CreateReach(Room room)
    {
        PathfindingPreview preview = PathfindingPreview.Build(room.Level);
        var walker = new EnemyLimits { Habitat = EnemyHabitat.Land, Zone = EnemyZone.Basic, StepUp = Level.FullClickHeight, Drop = Level.FullClickHeight };
        EnemyReachArea area = EnemyReach.FindAll(preview, walker, flipped: false, new EnemyPlace(room, 1, 1));
        EnemyReachFloor floor = EnemyReachFloorBuilder.Build(preview, area, flipped: false);

        Assert.IsTrue(floor.SectorCount > 0);
        return new EnemyReachPicture { State = EnemyReachState.Shown, Preview = preview, Area = area, Floor = floor };
    }
}
