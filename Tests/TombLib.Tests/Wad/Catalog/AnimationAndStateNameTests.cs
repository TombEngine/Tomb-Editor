using TestSupport;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.Wad.Catalog;

/// <summary>The animations and states are named after what the engines call them (<c>lara_struct.h</c> and <c>tr3_civvy.cpp</c> of Tomb Engine, <c>diver.cpp</c> of tomb3 and <c>huskie.cpp</c> of tomb5).</summary>
[TestClass]
public class AnimationAndStateNameTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(45, "HANG_IDLE")]
    [DataRow(245, "KNEE_DEATH")]
    [DataRow(265, "TURN_180_START")]
    [DataRow(266, "TURN_180_END")]
    [DataRow(268, "MONKEY_TURN_180_END")]
    [DataRow(278, "REMOVE_PUZZLE")]
    [DataRow(280, "REMOVE_PUZZLE_UNDERWATER")]
    [DataRow(474, "VAULT_TO_CROUCH_1_STEP")]
    [DataRow(475, "VAULT_TO_CROUCH_2_STEP")]
    [DataRow(477, "CRAWL_JUMP_DOWN_1_STEP")]
    [DataRow(484, "WALL_CLIMB_TO_MONKEY")]
    [DataRow(488, "MONKEY_TO_WALL_CLIMB_OVERHEAD_END")]
    [DataRow(501, "ONWATER_TO_WALL_CLIMB")]
    [DataRow(505, "OVERHANG_IDLE_LEFT")]
    [DataRow(530, "OVERHANG_SLOPE_WALL_CLIMB_CONVEX")]
    [DataRow(539, "OVERHANG_EXIT_WALL_CLIMB")]
    [DataRow(542, "OVERHANG_EXIT_HANG")]
    [DataRow(563, "CRAWL_TURN_180_START")]
    [DataRow(564, "CRAWL_TURN_180_END")]
    [DataRow(568, "LEDGE_JUMP_BACK_END")]
    [DataRow(569, "UNDERWATER_WALL_KICK")]
    [DataRow(575, "CEILING_LEVER_SWITCH")]
    public void AnAnimationOfLaraInTombEngineHasTheNameOfTheEngine(int animation, string name)
        => Assert.AreEqual(name, TrCatalog.GetAnimationName(TRVersion.Game.TombEngine, 0, (uint)animation));

    [TestMethod]
    [DataRow(192, "TREAD_WATER_VAULT_1_STEP_DOWN_TO_STAND")]
    [DataRow(197, "TREAD_WATER_VAULT_1_STEP_UP_TO_CROUCH")]
    public void AStateOfLaraInTombEngineHasTheNameOfTheEngine(int state, string name)
        => Assert.AreEqual(name, TrCatalog.GetStateName(TRVersion.Game.TombEngine, 0, (uint)state));

    [TestMethod]
    public void TheCivilianFallsWithAnimation30()
    {
        Assert.AreEqual("FALL_4CLICKS", TrCatalog.GetAnimationName(TRVersion.Game.TombEngine, 247, 30));
        Assert.AreEqual("RUN_TO_WALK_RIGHT", TrCatalog.GetAnimationName(TRVersion.Game.TombEngine, 247, 31));
    }

    [TestMethod]
    public void TheStatesOfTheDiverOfTR3AreUnderTheDiver()
    {
        Assert.AreEqual("SDIVER_STATE_SWIM", TrCatalog.GetStateName(TRVersion.Game.TR3, 26, 1));
        Assert.AreEqual("STOP", TrCatalog.GetStateName(TRVersion.Game.TR3, 22, 1), "The dog has its own states.");
    }

    /// <summary>The husky has another number in Tomb Engine than in TR5.</summary>
    [TestMethod]
    [DataRow(TRVersion.Game.TR5, 85)]
    [DataRow(TRVersion.Game.TombEngine, 130)]
    public void TheHuskyHasItsNamesInBothEngines(TRVersion.Game version, int id)
    {
        Assert.AreEqual("STOP_TO_SLEEP", TrCatalog.GetAnimationName(version, (uint)id, 0));
        Assert.AreEqual("CROUCH_TO_STOP", TrCatalog.GetAnimationName(version, (uint)id, 24));
        Assert.AreEqual("STOP", TrCatalog.GetStateName(version, (uint)id, 1));
        Assert.AreEqual("CROUCH_ATTACK", TrCatalog.GetStateName(version, (uint)id, 12));
    }

    [TestMethod]
    public void TheVentilatorOfTR5HasNoNamesOfTheHusky()
        => Assert.AreEqual("Animation 0", TrCatalog.GetAnimationName(TRVersion.Game.TR5, 130, 0));
}
