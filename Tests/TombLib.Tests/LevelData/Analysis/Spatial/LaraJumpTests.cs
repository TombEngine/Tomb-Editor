using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Spatial;

/// <summary>
/// The jumps of Lara are read again from the wad that ships with the editor, so the numbers cannot drift from her animations, and the heights and gaps that
/// follow from them are pinned.
/// </summary>
[TestClass]
public class LaraJumpTests
{
    private const int Click = 256;

    // The animations of Lara by number, as TombEngine names them in Game/Lara/lara_struct.h, and the state of a forward jump.
    private const int Run = 0;
    private const int StandToJumpUp = 26;
    private const int JumpUp = 28;
    private const int StandToJump = 73;
    private const int JumpUpStart = 91;
    private const int Reach = 95;
    private const int PoleJumpBack = 327;
    private const uint JumpForwardState = 3;

    private static readonly Lazy<WadMoveable> s_lara = new(LoadLara);

    [TestMethod]
    public void TheSpeedsAndTheStartOfEachJumpAreThoseOfTheAnimationsInTheShippedWad()
    {
        foreach (WadAnimation start in JumpsFrom(Run))
            AssertStart(LaraJump.Running, start);

        foreach (WadAnimation start in JumpsFrom(StandToJump))
            AssertStart(LaraJump.Standing, start);

        AssertStart(LaraJump.Up, s_lara.Value.Animations[StandToJumpUp]);
        AssertStart(LaraJump.Up, s_lara.Value.Animations[JumpUpStart]);
    }

    [TestMethod]
    public void TheJumpOffAPoleIsTheOneOfTheAnimationInTheShippedWad()
    {
        WadAnimation back = s_lara.Value.Animations[PoleJumpBack];
        AssertStart(LaraJump.OffPole, back);
        AssertGap(2.02f, LaraJump.OffPole.LongestGap(0, grab: true));
        Assert.AreEqual(2.0f, MovementProfile.Default.PoleGap, "The start value of the limits is what she grabs at the height that she jumps from.");
    }

    [TestMethod]
    public void TheHeightOfTheHandsIsTheTopOfHerInTheAnimationsInTheShippedWad()
    {
        Assert.AreEqual(LaraJump.ReachHeight, TopOf(Reach), "The reach of a forward jump.");
        Assert.AreEqual(LaraJump.ReachHeightUp, TopOf(JumpUp), "The jump up.");
    }

    [TestMethod]
    public void AJumpUpRises954AndNeedsAlmostEightClicksOfRoom_AForwardJumpRises784AndNeedsAlmostSeven()
    {
        Assert.AreEqual(954, LaraJump.Up.Rise);
        Assert.AreEqual(1824, LaraJump.Up.ClearCeiling);
        Assert.AreEqual(784, LaraJump.Running.Rise);
        Assert.AreEqual(1551, LaraJump.Running.ClearCeiling);
        Assert.AreEqual(784, LaraJump.Standing.Rise);
        Assert.AreEqual(1551, LaraJump.Standing.ClearCeiling);

        int highestEdge = LaraJump.Up.Rise + LaraJump.ReachHeightUp;

        Assert.IsTrue(highestEdge >= 7 * Click && highestEdge < 8 * Click, "She grabs a ledge of seven clicks and none of eight.");
    }

    [TestMethod]
    [DataRow(-1, 3.03f, 3.44f, 2.1f, 2.41f)]
    [DataRow(0, 2.88f, 3.29f, 2.0f, 2.31f)]
    [DataRow(1, 2.74f, 3.15f, 1.9f, 2.22f)]
    [DataRow(2, 2.52f, 3.0f, 1.76f, 2.12f)]
    [DataRow(4, 2.01f, 2.64f, 1.42f, 1.88f)]
    [DataRow(6, null, 1.76f, null, 1.29f)]
    [DataRow(7, null, null, null, null)]
    public void TheLongestGapGetsShorterTheHigherTheTargetIs(int clicks, float? runningLand, float? runningGrab, float? standingLand, float? standingGrab)
    {
        AssertGap(runningLand, LaraJump.Running.LongestGap(clicks * Click, grab: false));
        AssertGap(runningGrab, LaraJump.Running.LongestGap(clicks * Click, grab: true));
        AssertGap(standingLand, LaraJump.Standing.LongestGap(clicks * Click, grab: false));
        AssertGap(standingGrab, LaraJump.Standing.LongestGap(clicks * Click, grab: true));
    }

    [TestMethod]
    [DataRow(7, 2.88f, 3.29f)]
    [DataRow(6, 2.67f, 3.08f)]
    [DataRow(5, 2.01f, 2.42f)]
    [DataRow(4, 1.49f, 1.98f)]
    public void ALowCeilingCutsARunningJumpShort(int ceilingClicks, float land, float grab)
    {
        AssertGap(land, LaraJump.Running.LongestGap(0, grab: false, ceilingClicks * Click));
        AssertGap(grab, LaraJump.Running.LongestGap(0, grab: true, ceilingClicks * Click));
    }

    [TestMethod]
    public void AJumpPassesALowSpotWhereItIsLow_AndHitsItWhereItIsHigh()
    {
        // The same low ceiling over the whole gap of two sectors, over its first half sector, and as a beam that hangs under the top of the arc.
        Assert.IsFalse(LaraJump.Running.Crosses(2.0f, 0, grab: false, static _ => 4 * Click));
        Assert.IsTrue(LaraJump.Running.Crosses(2.0f, 0, grab: false, static distance => distance is > 0.0f and < 512.0f ? 4 * Click : 8 * Click));
        Assert.IsFalse(LaraJump.Running.Crosses(2.5f, 0, grab: false, static distance => distance is > 1200.0f and < 1500.0f ? 4 * Click : 8 * Click));
    }

    [TestMethod]
    public void HerHeadGetsUpToSixClicksButTheCheckCountsOnFive()
    {
        Assert.IsNotNull(LaraJump.Running.LongestGapToSwing(6 * Click));
        Assert.IsNull(LaraJump.Running.LongestGapToSwing(6 * Click + 32));

        float five = LaraJump.Running.LongestGapToSwing(5 * Click)!.Value;
        Assert.IsTrue(five > LaraJump.Running.LongestGapToSwing(6 * Click) && five < LaraJump.Running.LongestGapToSwing(3 * Click), "The lower the swing, the farther.");

        var limits = new JumpLimits(MovementProfile.Default);
        Assert.IsNotNull(limits.Swing(5 * Click));
        Assert.IsNull(limits.Swing(5 * Click + 1));
    }

    [TestMethod]
    public void TheLongestFallThatSheSurvivesEndsBeforeTheDeadlySpeed()
    {
        const int DeadlySpeed = 154;
        int fallen = 0;

        for (int speed = 0; ;)
        {
            speed += speed < 128 ? 6 : 1;

            if (speed >= DeadlySpeed)
                break;

            fallen += speed;
        }

        Assert.AreEqual(MovementRules.SurvivedFall, fallen);
    }

    private static void AssertGap(float? expected, float? actual)
    {
        Assert.AreEqual(expected is null, actual is null);

        if (expected is { } gap)
            Assert.AreEqual(gap, actual!.Value, 0.0051f);
    }

    // The jump command of an animation, and the way that the animation carries her over the ground.
    private static void AssertStart(LaraJump jump, WadAnimation start)
    {
        WadAnimCommand command = start.AnimCommands.Single(static command => command.Type == WadAnimCommandType.SetJumpDistance);
        float distance = 0.0f;

        for (int frame = 0; frame <= start.EndFrame; frame++)
            distance += start.StartVelocity + (start.EndVelocity - start.StartVelocity) * frame / Math.Max((int)start.EndFrame, 1);

        Assert.AreEqual(-jump.RiseSpeed, command.Parameter1, start.Name);
        Assert.AreEqual(jump.ForwardSpeed, command.Parameter2, start.Name);
        Assert.AreEqual(jump.StartDistance, distance, 0.01f, start.Name);
    }

    private static IEnumerable<WadAnimation> JumpsFrom(int animation)
    {
        WadAnimation[] starts =
        [
            .. s_lara.Value.Animations[animation].StateChanges
                .Where(static change => change.StateId == JumpForwardState)
                .SelectMany(static change => change.Dispatches)
                .Select(static dispatch => s_lara.Value.Animations[(int)dispatch.NextAnimation])
        ];

        Assert.AreNotEqual(0, starts.Length, "The animation starts a forward jump.");
        return starts;
    }

    // The boxes of the wad count downward or upward, so the top is the larger end.
    private static float TopOf(int animation)
        => s_lara.Value.Animations[animation].KeyFrames.Max(static frame => Math.Max(frame.BoundingBox.Minimum.Y, frame.BoundingBox.Maximum.Y));

    private static WadMoveable LoadLara()
    {
        string path = Path.Combine(RepositoryLocator.FindRoot(), "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2");

        return Wad2Loader.LoadFromFile(path, true).Moveables[WadMoveableId.Lara];
    }
}
