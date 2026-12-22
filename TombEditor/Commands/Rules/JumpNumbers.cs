#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Rules;

/// <summary>The jumps of Lara, measured from her animations.</summary>
/// <param name="Source">Where the numbers come from.</param>
/// <param name="Up">The jump straight up.</param>
/// <param name="Running">The running jump.</param>
/// <param name="Standing">The jump forward from standing.</param>
public sealed record JumpNumbers(
    [property: Description("Where the numbers come from and what they are good for.")] string Source,
    [property: Description("The jump straight up, with her arms raised.")] JumpUpNumbers Up,
    [property: Description("The running jump, after a run-up of about one sector.")] JumpForwardNumbers Running,
    [property: Description("The jump forward from standing.")] JumpForwardNumbers Standing)
{
    private const string Measured =
        "Measured from Lara's animations in TombEngine.wad2, the wad that ships with the editor, and moved frame by frame by the rules of TombEngine. The classic engines jump by the same rules, and their "
        + "own Lara usually has the same speeds, but that is not measured. The gaps are the most that is possible, taking off at the very edge: build shorter ones, up to landingGap and grabGap of movement.";

    // The rows of the tables, in clicks.
    private static readonly int[] s_rises = [-4, -2, -1, 0, 1, 2, 3, 4, 5, 6];
    private static readonly int[] s_ceilings = [4, 5, 6];

    /// <summary>Gets the jumps that the editor measured (<see cref="LaraJump"/>).</summary>
    internal static JumpNumbers Default { get; } = new(
        Measured,
        new JumpUpNumbers(LaraJump.Up.Rise, LaraJump.Up.ClearCeiling, LaraJump.Up.Rise + LaraJump.ReachHeightUp),
        Of(LaraJump.Running),
        Of(LaraJump.Standing));

    private static JumpForwardNumbers Of(LaraJump jump)
    {
        return new JumpForwardNumbers(
            jump.Rise,
            jump.ClearCeiling,
            [.. s_rises.Select(clicks => new JumpGapAtRise(clicks, Gap(jump, clicks, false, null), Gap(jump, clicks, true, null)))],
            [.. s_ceilings.Select(clicks => new JumpGapUnderCeiling(clicks, Gap(jump, 0, false, clicks), Gap(jump, 0, true, clicks)))]);
    }

    // Rounded down, so that a gap of the answer is always one she crosses.
    private static float? Gap(LaraJump jump, int riseClicks, bool grab, int? ceilingClicks)
    {
        float? gap = jump.LongestGap(riseClicks * Level.FullClickHeight, grab, ceilingClicks * Level.FullClickHeight);

        return gap is { } sectors ? MathF.Floor(sectors * 100.0f) / 100.0f : null;
    }
}

/// <summary>The heights of a jump straight up.</summary>
/// <param name="Rise">How high her feet rise.</param>
/// <param name="ClearCeiling">How high the ceiling must be.</param>
/// <param name="HighestEdge">The highest edge she grabs.</param>
public sealed record JumpUpNumbers(
    [property: Description("How high her feet rise above the floor, in world units (256 per click).")] int Rise,
    [property: Description("How high above the floor the ceiling must be for her not to hit it, in world units; a lower one stops her there.")] int ClearCeiling,
    [property: Description("How high above the floor her hands get, in world units: the highest edge that she grabs. A ledge of 7 clicks is in reach and one of 8 is not.")] int HighestEdge);

/// <summary>The heights and the longest gaps of a jump forward.</summary>
/// <param name="Rise">How high her feet rise.</param>
/// <param name="ClearCeiling">How high the ceiling must be.</param>
/// <param name="LongestGaps">The longest gaps by the rise of the target.</param>
/// <param name="UnderLowCeilings">The longest gaps by the height of the ceiling.</param>
public sealed record JumpForwardNumbers(
    [property: Description("How high her feet rise above the take-off, in world units (256 per click).")] int Rise,
    [property: Description("How high above the take-off the ceiling must be for her not to hit it, in world units; a lower one cuts the jump short (underLowCeilings).")] int ClearCeiling,
    [property: Description("The longest gap under a high ceiling, by how much higher the target is than the take-off.")] IReadOnlyList<JumpGapAtRise> LongestGaps,
    [property: Description("The longest gap to a target at the height of the take-off when the ceiling is low all the way.")] IReadOnlyList<JumpGapUnderCeiling> UnderLowCeilings);

/// <summary>The longest gaps to a target of a height.</summary>
/// <param name="TargetRiseClicks">The height of the target.</param>
/// <param name="Land">The longest gap that is landed.</param>
/// <param name="Grab">The longest gap that is grabbed.</param>
public sealed record JumpGapAtRise(
    [property: Description("How much higher the target is than the take-off, in clicks; negative when lower.")] int TargetRiseClicks,
    [property: Description("The longest gap in sectors after which she lands on her feet; null when she never does.")] float? Land,
    [property: Description("The longest gap in sectors after which she grabs the edge; null when she never does (a target well below the take-off passes too fast to grab).")] float? Grab);

/// <summary>The longest gaps under a low ceiling.</summary>
/// <param name="CeilingClicks">The height of the ceiling.</param>
/// <param name="Land">The longest gap that is landed.</param>
/// <param name="Grab">The longest gap that is grabbed.</param>
public sealed record JumpGapUnderCeiling(
    [property: Description("How high the ceiling is above the take-off, in clicks.")] int CeilingClicks,
    [property: Description("The longest gap in sectors after which she lands on her feet.")] float? Land,
    [property: Description("The longest gap in sectors after which she grabs the edge.")] float? Grab);
