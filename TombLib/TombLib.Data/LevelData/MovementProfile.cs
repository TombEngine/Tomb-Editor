#nullable enable

using System.Collections.Generic;
using System.Globalization;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData;

/// <summary>
/// The movement limits of Lara that the spatial queries judge a level by: how high she steps, climbs and crawls, how much room she needs, how far she
/// drops without harm, and how far she jumps. Heights are world units (256 is one click, 1024 one sector); gaps are sectors.
/// </summary>
/// <remarks>
/// <para>
/// The heights come from the engines; the comments of the properties name the file and the function they are read from (TRX for the classic engines,
/// TombEngine for TEN). The movement rules are the same in every engine that Tomb Editor builds for; only crawling differs, which the third game added.
/// TRX lets Lara crawl in the first two games too, but a level for them is judged without it until the builder ticks it (<see cref="LevelSettings.LaraCanCrawl"/>).
/// </para>
/// <para>
/// The jump gaps are the rules of thumb of the builders, counted as empty sectors between the edge Lara runs off and the edge she reaches: she lands on
/// her feet across two empty sectors and grabs the edge across three, each up to a floor one click higher. For another height the flight of her jump says how much
/// shorter or longer the gap can be (<see cref="Analysis.Spatial.JumpLimits"/>): across three sectors she does not get up two clicks, across two she gets up four.
/// </para>
/// <para>
/// A level keeps its own profile in its settings (<see cref="LevelSettings.MovementProfile"/>, saved with the project), so a builder who wants shorter jumps or the
/// reach measured from the animations sets it once, and every judgement of the level follows it. <see cref="Of"/> gives the profile that a level is judged by.
/// </para>
/// </remarks>
/// <param name="StepHeight">The highest step Lara walks up or down without climbing or dropping.</param>
/// <param name="ClimbHeight">The highest ledge Lara reaches from the floor, by pulling up or by jumping up and grabbing it.</param>
/// <param name="CrawlHeight">The least room between floor and ceiling that Lara crawls through, or 0 when she does not crawl.</param>
/// <param name="Headroom">The least room between floor and ceiling that Lara stands and walks in.</param>
/// <param name="SwimHeight">The least room in water that Lara swims through.</param>
/// <param name="SafeDropHeight">The longest fall that does not hurt Lara.</param>
/// <param name="WaterExitHeight">The highest floor above the water surface that Lara climbs out onto.</param>
/// <param name="LandingGap">The longest gap, in sectors, that Lara clears with a running jump and lands on her feet, on a floor one click higher.</param>
/// <param name="GrabGap">The longest gap, in sectors, that Lara clears with a running jump when she grabs the far edge, one click higher.</param>
/// <param name="JumpLandingRise">How much higher than the take-off the far floor may be for Lara to land on it.</param>
/// <param name="JumpGrabRise">How much higher than the take-off the far edge may be for Lara to grab it.</param>
/// <param name="RopeGap">How far from the place where a rope hangs an edge may be, in sectors, for Lara to get there when she swings on the rope and jumps off.</param>
/// <param name="PoleGap">How far from a pole an edge may be, in sectors, for Lara to get there when she jumps off the pole.</param>
public sealed record MovementProfile(
    int StepHeight,
    int ClimbHeight,
    int CrawlHeight,
    int Headroom,
    int SwimHeight,
    int SafeDropHeight,
    int WaterExitHeight,
    float LandingGap,
    float GrabGap,
    int JumpLandingRise,
    int JumpGrabRise,
    float RopeGap,
    float PoleGap)
{
    /// <summary>The highest value of a height of a profile, in world units: 32 clicks.</summary>
    public const int MaxHeight = 32 * Click;

    /// <summary>The longest gap of a profile, in sectors.</summary>
    public const float MaxGap = 8.0f;

    private const int Click = Level.FullClickHeight;

    /// <summary>
    /// Gets the profile of the engines: the limits of the classic engines and of TombEngine, with crawling.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>Step: 384, <c>STEPUP_HEIGHT</c> in TRX <c>game/lara/const.h</c>, the bounds of the walk and run collision in
    /// <c>game/lara/col/land.c</c>; TombEngine has the same value in <c>Game/Lara/lara.h</c>. A step of one click is walked, two clicks are climbed.</description></item>
    /// <item><description>Climb: seven clicks, <c>M_MAX_HIGH_CLICKS</c> in <c>M_IsHighVault</c> of TRX <c>game/lara/col/vault.c</c>; TombEngine
    /// <c>TestLaraLedgeAutoJump</c> in <c>Game/Lara/lara_tests.cpp</c> accepts up to 7.5 clicks.</description></item>
    /// <item><description>Crawl: 400, <c>LARA_HEIGHT_CROUCH</c> in TRX <c>game/lara/const.h</c>; TombEngine has <c>LARA_HEIGHT_CRAWL</c> 350. A crawlspace of two
    /// clicks fits both.</description></item>
    /// <item><description>Headroom: 762, <c>LARA_HEIGHT</c> in TRX <c>game/lara/const.h</c> (TombEngine: <c>CLICK(3) - 1</c>). Three clicks are enough.</description></item>
    /// <item><description>Swim: one click. A Lara who swims level takes 200 units of height in TR2 to TR5 and TRX (<c>M_Swim</c> in TRX <c>game/lara/col/swim.c</c>,
    /// <c>LaraSwimCollision</c> of TR3 to TR5) and 254 in TombEngine (<c>LARA_HEIGHT_UNDERWATER</c> in <c>Game/Lara/lara.h</c>); an opening must be higher than that.
    /// Only the first TR1, and TRX with wading switched off, wants 400.</description></item>
    /// <item><description>Safe drop: ten clicks. Falling speed grows by <c>GRAVITY</c> (6) a frame up to <c>FAST_FALL_SPEED</c> (128) and by one after it
    /// (<c>Lara_Animate</c> in TRX <c>game/lara/common.c</c>), and a landing hurts once the speed passes <c>DAMAGE_START</c> (140, <c>game/lara/col/jump.c</c>),
    /// which is a fall of 2610 units.</description></item>
    /// <item><description>Water exit: just under two clicks, the bound of <c>M_TestWaterClimbOut</c> in TRX <c>game/lara/col/swim.c</c>.</description></item>
    /// </list>
    /// <para>
    /// The gaps of ropes and poles are rules of thumb, and leave out how high the edge is: Lara climbs first. A rope: TombEngine lets it swing up to 49 degrees and throws her off with 70 units a frame
    /// (<c>UpdateRopeSwing</c> and <c>JumpOffRope</c> in <c>Objects/Generic/Object/rope.cpp</c>), which carries her about two and a half sectors from where she lets go, and the swing adds how far
    /// the rope has swung out. A pole: the jump back of her animations in the wad of the editor (<see cref="Analysis.Spatial.LaraJump.OffPole"/>).
    /// </para>
    /// </remarks>
    public static MovementProfile Default { get; } = new(
        StepHeight: 384,
        ClimbHeight: 7 * Click,
        CrawlHeight: 400,
        Headroom: 762,
        SwimHeight: Click,
        SafeDropHeight: 10 * Click,
        WaterExitHeight: 2 * Click - 1,
        LandingGap: 2.0f,
        GrabGap: 3.0f,
        JumpLandingRise: Click,
        JumpGrabRise: 4 * Click,
        RopeGap: 4.0f,
        PoleGap: 2.0f);

    /// <summary>Gets whether Lara can crawl.</summary>
    public bool CanCrawl
        => CrawlHeight > 0;

    /// <summary>
    /// Gets the profile that a level is judged by: the one of its settings, without crawling where the engine or the builder says so.
    /// </summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The profile.</returns>
    public static MovementProfile Of(LevelSettings settings)
        => settings.MovementProfile.ForGame(settings.GameVersion, settings.LaraCanCrawl);

    /// <summary>Tells whether the builder left the movement limits of a level at the start values of its engine, the crawling included.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns><see langword="true"/> when a reset has nothing to do.</returns>
    public static bool IsDefaultOf(LevelSettings settings)
        => settings.MovementProfile == Default && settings.LaraCanCrawl is null;

    /// <summary>
    /// Gets the profile that a level of a game version is judged by: this one, or the same without crawling (<see cref="LaraRules.Crawls"/>).
    /// </summary>
    /// <param name="game">The game version of the level.</param>
    /// <param name="crawls">Whether the builder chose crawling for the level, or <see langword="null"/> for the start value of the engine.</param>
    /// <returns>The profile.</returns>
    public MovementProfile ForGame(TRVersion.Game game, bool? crawls = null)
        => EngineSpec.OfOrUnknown(game).Lara.Crawls(crawls) ? this : this with { CrawlHeight = 0 };

    /// <summary>
    /// Finds what makes the profile unusable: a height outside 0 to <see cref="MaxHeight"/>, a gap outside 0 to <see cref="MaxGap"/>, a step, headroom or swim
    /// height of 0, a climb lower than a step, a crawl height above the headroom, or a landing gap or rise above the grab gap or rise.
    /// </summary>
    /// <returns>One sentence per problem, naming the values; empty when the profile can be used.</returns>
    public IReadOnlyList<string> FindProblems()
    {
        var problems = new List<string>();

        void Height(string name, int value, int minimum)
        {
            if (value < minimum || value > MaxHeight)
                problems.Add($"The {name} is {value}; it must be from {minimum} to {MaxHeight} world units.");
        }

        void Gap(string name, float value)
        {
            if (float.IsFinite(value) && value >= 0.0f && value <= MaxGap)
                return;

            string given = value.ToString(CultureInfo.InvariantCulture);
            string longest = MaxGap.ToString(CultureInfo.InvariantCulture);

            problems.Add($"The {name} is {given}; it must be from 0 to {longest} sectors.");
        }

        Height("step height", StepHeight, 1);
        Height("climb height", ClimbHeight, 0);
        Height("crawl height", CrawlHeight, 0);
        Height("headroom", Headroom, 1);
        Height("swim height", SwimHeight, 1);
        Height("safe drop height", SafeDropHeight, 0);
        Height("water exit height", WaterExitHeight, 0);
        Height("jump landing rise", JumpLandingRise, 0);
        Height("jump grab rise", JumpGrabRise, 0);
        Gap("landing gap", LandingGap);
        Gap("grab gap", GrabGap);
        Gap("rope gap", RopeGap);
        Gap("pole gap", PoleGap);

        if (ClimbHeight < StepHeight)
            problems.Add($"The climb height ({ClimbHeight}) is lower than the step height ({StepHeight}): a ledge that is no step must be one Lara climbs.");

        if (CrawlHeight > Headroom)
            problems.Add($"The crawl height ({CrawlHeight}) is above the headroom ({Headroom}): Lara crawls only where she cannot stand.");

        if (LandingGap > GrabGap)
            problems.Add("The landing gap is longer than the grab gap: a gap Lara lands across is one she can grab across too.");

        if (JumpLandingRise > JumpGrabRise)
            problems.Add($"The jump landing rise ({JumpLandingRise}) is above the jump grab rise ({JumpGrabRise}): a floor Lara lands on is an edge she can grab too.");

        return problems;
    }

    /// <summary>Gets the least room that Lara gets through, crawling when she can.</summary>
    public int LeastHeight
        => CanCrawl ? CrawlHeight : Headroom;
}
