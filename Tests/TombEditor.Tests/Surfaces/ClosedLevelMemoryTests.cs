using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using TestSupport;
using TombEditor.Commands.LevelFiles;
using TombEditor.Navigation;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The main window stays while levels come and go: it, its panels and the services of the program let go of every level that was closed. <see cref="DockPanelsTests"/> has the same question for each
/// panel alone, which names the panel at fault.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosedLevelMemoryTests
{
    [TestMethod]
    public void TheMainWindowLetsGoOfEveryLevelThatWasClosed() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        WeakReference[] closed = [WorkInAnotherLevel(rig), WorkInAnotherLevel(rig), WorkInAnotherLevel(rig)];

        _ = WorkInAnotherLevel(rig);
        CollectGarbage();

        CollectionAssert.AreEqual(new[] { false, false, false }, closed.Select(static level => level.IsAlive).ToArray(), "Whether a closed level is still there, the oldest first.");
    });

    // Without a collection of the test: the memory of the closed level comes back soon after the next one is opened, and not when the runtime needs it much later.
    [TestMethod]
    public void TheMemoryOfAClosedLevelComesBackAfterTheNextOneIsOpened() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        OpenAsFromAFile(rig);
        WeakReference closed = OpenAsFromAFile(rig);

        for (var time = Stopwatch.StartNew(); closed.IsAlive && time.Elapsed < TimeSpan.FromSeconds(10);)
        {
            SurfaceRig.PumpUntilIdle();
            Thread.Sleep(20);
        }

        Assert.IsFalse(closed.IsAlive);
    });

    [TestMethod]
    public void AClosedLevelWhoseRoomIsStillHeldIsFound() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        WeakReference closed = WorkInAnotherLevel(rig);
        Room held = rig.Workspace.Room;

        _ = WorkInAnotherLevel(rig);
        CollectGarbage();

        Assert.IsTrue(closed.IsAlive);
        GC.KeepAlive(held);
    });

    // Opens a level and uses the views of every mode, the selection and the undo history on it. No local of the test may hold the level, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference WorkInAnotherLevel(SurfaceRig rig)
    {
        Workspace workspace = rig.Workspace;
        (Level level, FixtureHandles handles) = FixtureLevel.CreateLevel();

        workspace.Open(level);
        SurfaceRig.Pump();

        foreach (EditorMode mode in new[] { EditorMode.Map2D, EditorMode.FaceEdit, EditorMode.Lighting, EditorMode.Geometry })
        {
            workspace.Modes.SwitchMode(mode);
            SurfaceRig.Pump();
        }

        workspace.Selection.SelectObject(handles.Door);
        SurfaceRig.Pump();
        workspace.Selection.SelectSectors(new SectorSelection { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 2) });
        workspace.Undo.PushGeometryChanged(handles.Annex);
        workspace.Get<RoomNavigation>().SelectRoom(handles.Annex);
        SurfaceRig.Pump();

        return new WeakReference(level);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference OpenAsFromAFile(SurfaceRig rig)
    {
        Level closed = rig.Workspace.Level;

        rig.Provider.GetRequiredService<LevelFileServices>().InstallImported(FixtureLevel.CreateLevel().Level);

        // The command that opens a level still holds the closed one here.
        GC.KeepAlive(closed);

        return new WeakReference(closed);
    }

    private static void CollectGarbage()
    {
        for (int pass = 0; pass < 10; pass++)
        {
            SurfaceRig.PumpUntilIdle();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }
}
