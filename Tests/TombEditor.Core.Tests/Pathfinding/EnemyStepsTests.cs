using TestSupport;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Pathfinding;

/// <summary>What the view says about the steps, the jumps and the swimming of an enemy is what the marked floor shows, for each enemy that is known of each engine.</summary>
[TestClass]
public sealed class EnemyStepsTests
{
    private const int Click = Level.FullClickHeight;

    // More than any enemy steps, and more than a room of the hall is deep.
    private const int HighestStep = 7;

    [TestInitialize]
    public void LoadCatalog()
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void TheNamedStepIsReachedAndOneClickMoreIsNot()
    {
        int asked = 0;

        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            (uint Slot, EnemyLimits Limits)[] walkers = EnemiesOf(version, EnemyHabitat.Land, EnemyHabitat.LandAndWater);

            for (int step = 1; step <= HighestStep && walkers.Length > 0; step++)
            {
                Scene scene = CreateStep(version, step * Click);

                foreach ((uint slot, EnemyLimits limits) in walkers)
                {
                    EnemySteps steps = EnemySteps.Of(limits);
                    string name = $"{version} slot {slot}, {step} clicks";

                    Assert.AreEqual(step * Click <= steps.Up, scene.IsReached(limits, fromFirst: true), name + " up");
                    Assert.AreEqual(step * Click <= steps.Down, scene.IsReached(limits, fromFirst: false), name + " down");
                    Assert.IsTrue(steps.Up % Click == 0 && steps.Down % Click == 0 && steps.Up >= Click && steps.Down >= Click, name);
                    asked++;
                }
            }
        }

        Assert.IsTrue(asked > 1000, asked.ToString());
    }

    // The text says that an enemy goes on land and in water when the marked floor has both.
    [TestMethod]
    [DataRow(false, DisplayName = "The land is the first room")]
    [DataRow(true, DisplayName = "The pool is the first room")]
    public void TheMarkedFloorHasLandAndWaterOnlyForWhoCrossesTheShore(bool isWaterFirst)
    {
        ForEachEnemy(version => CreateShore(version, isWaterFirst), (scene, limits, name) =>
        {
            // The crocodile of TR4 only finds its zone on the other side when the land comes first. The one of TR1 gets out of the water, but not back in.
            bool isAlwaysAmphibious = limits.Zone == EnemyZone.Amphibious || limits.Zone == EnemyZone.Crocodile && !isWaterFirst;

            foreach (bool fromLand in new[] { true, false })
            {
                bool crosses = isAlwaysAmphibious || !fromLand && limits is { Zone: EnemyZone.Skeleton, InWater: not null };
                EnemyReachFloor floor = scene.Find(limits, fromLand);

                Assert.AreEqual(crosses, scene.IsReached(limits, fromLand), $"{name} from land {fromLand}");
                Assert.AreEqual((crosses || !fromLand, crosses || fromLand), (floor.HasWater, floor.HasDryLand), $"{name} from land {fromLand}");
            }
        }, EnemyHabitat.Land, EnemyHabitat.LandAndWater);
    }

    [TestMethod]
    public void OnlyWhoIsSaidToJumpCrossesAGap()
        => ForEachEnemy(static version => CreateGap(version), static (scene, limits, name) => Assert.AreEqual(limits.Jumps, scene.IsReached(limits, fromFirst: true), name),
            EnemyHabitat.Land, EnemyHabitat.LandAndWater);

    [TestMethod]
    public void OnlyWhoIsSaidToUseMonkeySwingsCrossesBelowOne()
        => ForEachEnemy(static version => CreateStep(version, HighestStep * Click, SectorFlags.Monkey),
            static (scene, limits, name) => Assert.AreEqual(limits.UsesMonkeySwings, scene.IsReached(limits, fromFirst: true), name),
            EnemyHabitat.Land, EnemyHabitat.LandAndWater);

    [TestMethod]
    public void NoStepStopsWhoFliesOrSwims()
    {
        ForEachEnemy(static version => CreateStep(version, HighestStep * Click), IsReachedBothWays, EnemyHabitat.Air);
        ForEachEnemy(static version => CreateStep(version, HighestStep * Click, inWater: true), IsReachedBothWays, EnemyHabitat.Water);

        // Who swims stays in the water, and who flies crosses a pool.
        ForEachEnemy(static version => CreateShore(version, isWaterFirst: false), static (scene, limits, name) => Assert.IsFalse(scene.IsReached(limits, fromFirst: false), name), EnemyHabitat.Water);
        ForEachEnemy(static version => CreateShore(version, isWaterFirst: false), IsReachedBothWays, EnemyHabitat.Air);

        static void IsReachedBothWays(Scene scene, EnemyLimits limits, string name)
            => Assert.IsTrue(scene.IsReached(limits, fromFirst: true) && scene.IsReached(limits, fromFirst: false), name);
    }

    private static void ForEachEnemy(Func<TRVersion.Game, Scene> create, Action<Scene, EnemyLimits, string> test, params EnemyHabitat[] habitats)
    {
        int asked = 0;

        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            (uint Slot, EnemyLimits Limits)[] enemies = EnemiesOf(version, habitats);

            if (enemies.Length == 0)
                continue;

            Scene scene = create(version);

            foreach ((uint slot, EnemyLimits limits) in enemies)
            {
                test(scene, limits, $"{version} slot {slot}");
                asked++;
            }
        }

        Assert.IsTrue(asked > 0);
    }

    private static (uint Slot, EnemyLimits Limits)[] EnemiesOf(TRVersion.Game version, params EnemyHabitat[] habitats)
        => [.. from entry in EngineSpec.OfOrUnknown(version).Enemies.Movements
               where entry.Value.Limits is { } limits && habitats.Contains(limits.Habitat)
               select (entry.Key, entry.Value.Limits)];

    // A hall whose second half lies higher.
    private static Scene CreateStep(TRVersion.Game version, int height, SectorFlags flags = SectorFlags.None, bool inWater = false)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6, ceiling: 20 * Click);

        hall.Floor(new RectangleInt2(4, 1, 6, 4), height).Flags(new RectangleInt2(1, 1, 6, 4), flags);

        if (inWater)
            hall.Room.Properties.Type = RoomType.Water;

        return new Scene(builder.Build(), new EnemyPlace(hall.Room, 2, 2), new EnemyPlace(hall.Room, 5, 2));
    }

    // A pit that is deeper than any step, one sector wide.
    private static Scene CreateGap(TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 8, 6, ceiling: 20 * Click);

        hall.Floor(new RectangleInt2(4, 1, 4, 4), -HighestStep * Click);
        return new Scene(builder.Build(), new EnemyPlace(hall.Room, 2, 2), new EnemyPlace(hall.Room, 6, 2));
    }

    // A dry room and one full of water side by side. The bank is a click higher, because TombEngine makes one box of dry and wet floors of one height.
    private static Scene CreateShore(TRVersion.Game version, bool isWaterFirst)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder dry = builder.AddRoom("Dry", 6, 6, slot: isWaterFirst ? 1 : 0);
        RoomBuilder water = builder.AddRoom("Water", 6, 6, new VectorInt3(4, 0, 0), slot: isWaterFirst ? 0 : 1);

        dry.Portal(new RectangleInt2(5, 1, 5, 4), PortalDirection.WallPositiveX, water.Room);
        dry.Floor(new RectangleInt2(1, 1, 4, 4), Click);
        water.Room.Properties.Type = RoomType.Water;
        return new Scene(builder.Build(), new EnemyPlace(dry.Room, 2, 2), new EnemyPlace(water.Room, 3, 2));
    }

    private sealed class Scene(Level level, EnemyPlace first, EnemyPlace second)
    {
        private readonly PathfindingPreview _preview = PathfindingPreview.Build(level);

        public EnemyReachFloor Find(EnemyLimits limits, bool fromFirst)
            => EnemyReachFloorBuilder.Build(_preview, EnemyReach.FindAll(_preview, limits, flipped: false, fromFirst ? first : second), flipped: false);

        // Whether the floor that is shown for an enemy at one of the places has the other one.
        public bool IsReached(EnemyLimits limits, bool fromFirst)
        {
            (EnemyPlace from, EnemyPlace to) = fromFirst ? (first, second) : (second, first);
            EnemyReachFloor floor = Find(limits, fromFirst);

            Assert.IsTrue(Has(from), "The place of the enemy is reached.");
            return Has(to);

            bool Has(EnemyPlace place)
                => floor.Rooms.Any(room => room.Room == place.Room && room.Tiles.Any(tile => tile.Sector == new VectorInt2(place.X, place.Z)));
        }
    }
}
