using TestSupport;
using TombEditor.Extensions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// The ways of enemies and of Lara as an extension gets them from the editor, with the words for a refusal.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelWaysTests
{
    private const uint DogSlot = 91;

    [TestMethod]
    public void AnExtensionAsksForWaysInTheOpenLevel()
        => StaUiThread.Run(static () =>
        {
            using SurfaceRig rig = SurfaceRig.Create();
            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

            var level = rig.Provider.GetForExtension<IOpenLevel>("Ways");
            var enemies = rig.Provider.GetForExtension<IEnemyWays>("Ways");
            var lara = rig.Provider.GetForExtension<ILaraWays>("Ways");

            RoomId room = LevelCheckRuns.Await(level.ReadAsync())!.Rooms[0].Id;
            LevelPlace start = new(room, 1, 1), goal = new(room, 3, 4), wall = new(room, 0, 0);
            var dog = new WadSlot(WadObjectKind.Moveable, DogSlot);

            Assert.AreEqual(EnemyWayEnd.Free, LevelCheckRuns.Await(enemies.FindWayAsync(EnemySearch.From(dog, start), goal)).Way!.End);
            Assert.IsTrue(LevelCheckRuns.Await(lara.FindWayAsync(start, goal)).Way!.IsFound);

            Assert.AreEqual("No enemy can be at the start.", LevelCheckRuns.Await(enemies.FindReachAsync(EnemySearch.From(dog, wall))).Reason);
            Assert.AreEqual("The start or the goal is in a wall.", LevelCheckRuns.Await(lara.FindWayAsync(wall, goal)).Reason);
            Assert.AreEqual("Lara is not in the level, or she starts in a wall.", LevelCheckRuns.Await(lara.WalkThroughAsync()).Reason);

            Task<LaraWayOutcome> search = lara.FindWayAsync(start, goal);
            rig.Workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));
            LaraWayOutcome changed = LevelCheckRuns.Await(search);
            Assert.AreEqual((RefusalKind.Changed, "The level was changed during the search."), (changed.Refusal!.Value, changed.Reason));
        });
}
