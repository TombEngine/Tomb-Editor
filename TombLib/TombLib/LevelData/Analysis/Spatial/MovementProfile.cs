#nullable enable

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// The movement limits of Lara that the spatial queries judge a level by: how high she steps, climbs and crawls, how much room she needs, how far she
/// drops without harm, and how far she jumps. Heights are world units (256 is one click, 1024 one sector); gaps are sectors.
/// </summary>
/// <remarks>
/// <para>
/// The heights come from the engines; the comments of the properties name the file and the function they are read from (TRX for the classic engines,
/// TombEngine for TEN). The movement rules are the same in every engine that Tomb Editor builds for; only crawling differs, which the third game added.
/// </para>
/// <para>
/// The jump gaps are the rules of thumb of the builders, counted as empty sectors between the edge Lara runs off and the edge she reaches: she lands on
/// her feet across two empty sectors and grabs the edge across three. The exact reach comes from the animations of Lara in the wad and is slightly longer
/// than three sectors with a grab. The rise limits of a jump are rules of thumb too.
/// </para>
/// </remarks>
/// <param name="StepHeight">The highest step Lara walks up or down without climbing or dropping.</param>
/// <param name="ClimbHeight">The highest ledge Lara reaches from the floor, by pulling up or by jumping up and grabbing it.</param>
/// <param name="CrawlHeight">The least room between floor and ceiling that Lara crawls through, or 0 when the engine has no crawling.</param>
/// <param name="Headroom">The least room between floor and ceiling that Lara stands and walks in.</param>
/// <param name="SwimHeight">The least room in water that Lara swims through.</param>
/// <param name="SafeDropHeight">The longest fall that does not hurt Lara.</param>
/// <param name="WaterExitHeight">The highest floor above the water surface that Lara climbs out onto.</param>
/// <param name="LandingGap">The longest gap, in sectors, that Lara clears with a running jump and lands on her feet.</param>
/// <param name="GrabGap">The longest gap, in sectors, that Lara clears with a running jump when she grabs the far edge.</param>
/// <param name="JumpLandingRise">How much higher than the take-off the far floor may be for Lara to land on it.</param>
/// <param name="JumpGrabRise">How much higher than the take-off the far edge may be for Lara to grab it.</param>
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
    int JumpGrabRise)
{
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
    /// <item><description>Swim: 400, <c>LARA_HEIGHT_UW</c> in TRX <c>game/lara/const.h</c>.</description></item>
    /// <item><description>Safe drop: ten clicks. Falling speed grows by <c>GRAVITY</c> (6) a frame up to <c>FAST_FALL_SPEED</c> (128) and by one after it
    /// (<c>Lara_Animate</c> in TRX <c>game/lara/common.c</c>), and a landing hurts once the speed passes <c>DAMAGE_START</c> (140, <c>game/lara/col/jump.c</c>),
    /// which is a fall of 2610 units.</description></item>
    /// <item><description>Water exit: just under two clicks, the bound of <c>M_TestWaterClimbOut</c> in TRX <c>game/lara/col/swim.c</c>.</description></item>
    /// </list>
    /// </remarks>
    public static MovementProfile Default { get; } = new(
        StepHeight: 384,
        ClimbHeight: 7 * Click,
        CrawlHeight: 400,
        Headroom: 762,
        SwimHeight: 400,
        SafeDropHeight: 10 * Click,
        WaterExitHeight: 2 * Click - 1,
        LandingGap: 2.0f,
        GrabGap: 3.0f,
        JumpLandingRise: Click,
        JumpGrabRise: 2 * Click);

    /// <summary>Gets whether Lara can crawl.</summary>
    public bool CanCrawl
        => CrawlHeight > 0;

    /// <summary>
    /// Gets the profile of the engine of a game: the default one, without crawling for the first two games, which have none.
    /// </summary>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The profile.</returns>
    public static MovementProfile ForGame(TRVersion.Game game)
        => game.Native() is TRVersion.Game.TR1 or TRVersion.Game.TR2 ? Default with { CrawlHeight = 0 } : Default;

    /// <summary>Gets the least room that Lara gets through, crawling when she can.</summary>
    public int LeastHeight
        => CanCrawl ? CrawlHeight : Headroom;
}
