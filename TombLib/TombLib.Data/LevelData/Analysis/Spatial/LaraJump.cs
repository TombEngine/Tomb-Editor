#nullable enable

using System;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// A jump of Lara as TombEngine moves her, frame by frame: how high it rises, how high a ceiling it needs and how long a gap it crosses at the most.
/// </summary>
/// <remarks>
/// <para>
/// The speeds are the jump commands of her animations and the start distance is the way that the start animation carries her before she is in the air, both read from the wad
/// that ships with the editor (<c>TombEngine.wad2</c>); a test reads them again. The rules of the flight come from the TombEngine source: <c>AnimateItem</c>
/// (<c>Game/Animation/Animation.cpp</c>) for gravity, <c>GetCollisionInfo</c> (<c>Game/collision/collide_room.cpp</c>) and <c>LaraDeflectEdgeJump</c>
/// (<c>Game/Lara/lara_collide.cpp</c>) for walls and ceilings, <c>CanLand</c> (<c>Game/Lara/PlayerContext.cpp</c>) for the landing, and <c>lara_col_reach</c>
/// (<c>Game/Lara/lara_jump.cpp</c>) with <c>TestLaraHangJump</c> (<c>Game/Lara/lara_tests.cpp</c>) for the grab.
/// </para>
/// <para>
/// The gaps are the most that is possible: the jump starts at the very edge, straight ahead, and a grab is held in time. A level is built with less, which the limits of a
/// <see cref="MovementProfile"/> say.
/// </para>
/// </remarks>
/// <param name="RiseSpeed">How fast the jump starts upward, in units a frame.</param>
/// <param name="ForwardSpeed">How fast it goes forward in the air, in units a frame.</param>
/// <param name="StartDistance">How far the start of the jump carries her along the ground, in units, before she rises.</param>
/// <param name="BodyHeight">How high the game takes her to be in the jump, from her feet up, in units: what meets the ceiling.</param>
public sealed record LaraJump(int RiseSpeed, int ForwardSpeed, int StartDistance, int BodyHeight)
{
    /// <summary>How high above her feet she grabs in a forward jump, in units: the top of her in the reach animation.</summary>
    public const int ReachHeight = 757;

    /// <summary>How high above her feet she grabs in a jump up, in units: the top of her in the animation of the jump up.</summary>
    public const int ReachHeightUp = 873;

    private const int Gravity = 6;

    // From this speed on she falls faster by one unit a frame only, and from the next one on she falls freely and grabs nothing.
    private const int FastFall = 128;
    private const int FreeFall = 131;

    // LARA_HEIGHT_REACH: her height while she reaches and falls, a little more than in the jump.
    private const int ReachingBodyHeight = 820;

    // LARA_RADIUS, and the same with the factor of the reach.
    private const int Radius = 100;
    private const int ReachRadius = 120;

    // STEPUP_HEIGHT: how far a floor ahead may be above her feet without being a wall; BAD_JUMP_CEILING: how far a ceiling ahead may be below her head.
    private const int FloorAhead = 384;
    private const int CeilingAhead = 192;

    // How far before the edge a jump under a low ceiling may start too, and in which steps: an earlier start takes her under a low spot sooner or later.
    private const int EarliestStart = (int)Level.SectorSizeUnit;
    private const int StartStep = 128;

    private const int MaxFrames = 200;

    /// <summary>A jump forward from standing: the animations STAND_TO_JUMP and JUMP_FORWARD_START.</summary>
    public static LaraJump Standing { get; } = new(100, 50, 300, 767);

    /// <summary>A running jump: the animations RUN_JUMP_LEFT_START and RUN_JUMP_RIGHT_START.</summary>
    public static LaraJump Running { get; } = new(100, 75, 329, 767);

    /// <summary>A jump straight up with her arms raised: the animations STAND_TO_JUMP_UP and JUMP_UP_START.</summary>
    public static LaraJump Up { get; } = new(110, 2, 0, 870);

    /// <summary>The jump back off a pole: the animation POLE_JUMP_BACK.</summary>
    public static LaraJump OffPole { get; } = new(100, 50, 0, 767);

    /// <summary>Gets how high her feet rise above the floor she jumps from, in units, when no ceiling stops her.</summary>
    public int Rise
    {
        get
        {
            int rise = 0;

            for (int speed = RiseSpeed - Gravity; speed > 0; speed -= Gravity)
                rise += speed;

            return rise;
        }
    }

    /// <summary>Gets the height that a ceiling needs above the floor she jumps from, in units, so that she does not hit it: below it the jump is cut short.</summary>
    public int ClearCeiling
        => Rise + BodyHeight;

    /// <summary>Tells whether a ceiling stops the jump: she is a little taller while she reaches for an edge than in the jump alone.</summary>
    /// <param name="ceiling">How high the ceiling is above the floor she jumps from, in units.</param>
    /// <param name="grab">Whether she reaches for an edge.</param>
    /// <returns>Whether she hits it.</returns>
    public bool Hits(float ceiling, bool grab)
        => ceiling <= Rise + (grab ? Math.Max(BodyHeight, ReachingBodyHeight) : BodyHeight);

    /// <summary>
    /// Gets the longest gap that the jump crosses, in sectors: from the edge she leaves to the edge she reaches.
    /// </summary>
    /// <param name="rise">How much higher the target is than the take-off, in units; negative when lower.</param>
    /// <param name="grab">Whether she grabs the edge of the target, or lands on her feet.</param>
    /// <param name="ceiling">How high the ceiling is above the take-off all the way, in units, or <see langword="null"/> for a ceiling that is out of the way.</param>
    /// <returns>The gap, or <see langword="null"/> when she does not get there however short the gap is.</returns>
    public float? LongestGap(int rise, bool grab, int? ceiling = null)
    {
        int height = ceiling ?? int.MaxValue;
        float reach = Fly(StartDistance, rise, grab, _ => height);

        return reach > 0.0f ? reach / Level.SectorSizeUnit : null;
    }

    /// <summary>
    /// Gets the longest gap before a sector with a monkey swing that she catches in the jump: she does when her head touches the ceiling there while she reaches (<c>CanGrabMonkeySwing</c> in
    /// <c>Game/Lara/PlayerContext.cpp</c> of TombEngine, <c>LaraTestHangJump</c> of TR3 and TR4).
    /// </summary>
    /// <param name="ceiling">How high the ceiling of the sector is above the take-off, in units; negative when lower.</param>
    /// <returns>The gap, in sectors, or <see langword="null"/> when her head does not get up to the ceiling.</returns>
    public float? LongestGapToSwing(int ceiling)
    {
        float distance = StartDistance;
        float? farthest = null;
        int height = 0;

        for (int speed = RiseSpeed; speed > -FreeFall;)
        {
            speed -= speed > -FastFall ? Gravity : 1;
            height += speed;
            distance += ForwardSpeed;

            if (height + BodyHeight >= ceiling)
                farthest = distance / Level.SectorSizeUnit;
            else if (speed < 0)
                break;
        }

        return farthest;
    }

    /// <summary>
    /// Tells whether the jump crosses a gap under ceilings that change along the way, started at the edge or up to a sector before it.
    /// </summary>
    /// <param name="gap">The gap, in sectors.</param>
    /// <param name="rise">How much higher the target is than the take-off, in units; negative when lower.</param>
    /// <param name="grab">Whether she grabs the edge of the target, or lands on her feet.</param>
    /// <param name="ceilingAt">Gives the height of the ceiling above the take-off, in units, at a distance in units from the edge she leaves; negative before it.</param>
    /// <returns>Whether she reaches the target.</returns>
    public bool Crosses(float gap, int rise, bool grab, Func<float, int> ceilingAt)
    {
        for (int start = StartDistance; start >= StartDistance - EarliestStart; start -= StartStep)
        {
            if (Fly(start, rise, grab, ceilingAt) >= gap * Level.SectorSizeUnit)
                return true;
        }

        return false;
    }

    // Flies the jump from a place where she leaves the ground, in units after the edge, and gets how far away from the edge the target may be at the most.
    private float Fly(int start, int rise, bool grab, Func<float, int> ceilingAt)
    {
        int body = BodyHeight;
        int reach = ReachHeight;
        float distance = start;
        float farthest = 0.0f;
        int height = 0;

        // Upward; the engine counts down.
        int speed = RiseSpeed;

        for (int frame = 0; frame < MaxFrames; frame++)
        {
            bool freeFall = speed <= -FreeFall;

            speed -= speed > -FastFall ? Gravity : 1;
            height += speed;
            distance += ForwardSpeed;

            if (grab && speed < 0)
                body = ReachingBodyHeight;

            // A ceiling well below her head is a wall ahead of her: she goes no further.
            if (height + body - CeilingAhead > ceilingAt(distance + Radius))
                break;

            int ceiling = ceilingAt(distance);

            // The hands pass the edge between the last frame and this one.
            int hands = height + reach;
            bool passesEdge = Math.Min(hands, hands - speed) <= rise && rise <= Math.Max(hands, hands - speed);

            if (height + body >= ceiling)
            {
                height = ceiling - body;
                speed = Math.Min(speed, -1);
            }

            if (grab)
            {
                if (freeFall)
                    break;

                if (passesEdge && height < rise)
                    farthest = distance + ReachRadius;
            }
            else if (height >= rise - FloorAhead)
            {
                farthest = distance;
            }
            else if (speed < 0)
            {
                break;
            }
        }

        return farthest;
    }
}
