#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>The heights of a floor or a ceiling over a sector.</summary>
/// <param name="Center">The height in the middle.</param>
/// <param name="Lowest">The lowest corner.</param>
/// <param name="Highest">The highest corner.</param>
/// <param name="StepHalf">The world heights of a detached step half at its two diagonal corners, or <see langword="null"/> (then left out of the answer).</param>
public sealed record HeightRange(
    [property: Description("The world height in the middle of the sector, in world units (Y up, 256 per click).")] int Center,
    [property: Description("The world height of the lowest corner, in world units; with a detached step half, its corners count too.")] int Lowest,
    [property: Description("The world height of the highest corner, in world units; with a detached step half, its corners count too.")] int Highest,
    [property: Description("Only for a diagonal step or wall whose step half is detached (has heights of its own, see geometry.detach-halves): the world heights of the step half at its diagonal corner of the lower x and of the higher x, in world units, ghost blocks included; its third corner is the apex. Left out otherwise, when the step half is flat at the height of its apex.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StepHalfHeights? StepHalf = null);

/// <summary>A move of Lara across a side of a sector.</summary>
/// <param name="Side">The side.</param>
/// <param name="Kind">How she moves, or what stops her.</param>
/// <param name="To">The place she gets to.</param>
/// <param name="Rise">The difference of the floors.</param>
/// <param name="Opening">The least room where she passes.</param>
public sealed record SideMove(
    [property: Description("The side she leaves by: north (+Z), east (+X), south (-Z), west (-X), or vertical for up or down through water.")] Side Side,
    [property: Description("How she gets across: walk, crawl, climb (up to the climb height of the limits), ladder (a climbable wall), drop (a harmless fall), swim, enterWater or leaveWater; or what stops her: wall, tooHigh, tooLow (the room is too low to get through), fall (a drop that hurts), deadly (lava, fire or electricity), slope (she slides on her sector and cannot go up from it) or noSurface (under water with no surface to climb out at).")] MoveKind Kind,
    [property: Description("The place on the other side, or null for a wall.")] PlaceInfo? To,
    [property: Description("How much higher the floor on the other side is, at the side, in world units (negative for lower; 256 per click). Out of water, measured from the water surface.")] int Rise,
    [property: Description("The least room between floor and ceiling where she passes the side, in world units.")] int Opening);

/// <summary>The answer of <c>space.sector</c>.</summary>
/// <param name="Sector">The sector asked about.</param>
/// <param name="Place">The place Lara is in at the sector.</param>
/// <param name="Stance">Whether she stands, crawls or swims there.</param>
/// <param name="Floor">The heights of the floor.</param>
/// <param name="Ceiling">The heights of the ceiling.</param>
/// <param name="Clearance">The least room between floor and ceiling.</param>
/// <param name="Slope">Whether she slides on the floor.</param>
/// <param name="Deadly">Whether the floor kills her.</param>
/// <param name="Moves">The moves across the sides.</param>
/// <param name="Limits">The limits the moves were judged by.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record SectorAnswer(
    [property: Description("The sector that was asked about.")] SectorAddress Sector,
    [property: Description("The place Lara is in at that sector: the sector itself, or the floor or water below it that she falls to through floor portals.")] PlaceInfo Place,
    [property: Description("stands (the room is at least the headroom), crawls (only crawling fits), tooLow, or swims (water).")] Stance Stance,
    [property: Description("The floor that Lara collides with (ghost blocks included), in world heights.")] HeightRange Floor,
    [property: Description("The ceiling over her, through open ceiling portals, in world heights.")] HeightRange Ceiling,
    [property: Description("The headroom: the least room between floor and ceiling over the middle and the corners, in world units; Lara stands where it is at least the headroom of the limits.")] int Clearance,
    [property: Description("Whether the floor is a slope she slides on (it tilts more than two clicks across the sector along X or along Z, in TombEngine 36 degrees or more).")] bool Slope,
    [property: Description("Whether the floor kills her (lava, fire or electricity).")] bool Deadly,
    [property: Description("The step heights and moves across each side in the order north, east, south, west, then up and down through water; for each side the first move she can make, or what stops her.")] IReadOnlyList<SideMove> Moves,
    [property: Description("The movement limits the moves were judged by.")] MovementLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
