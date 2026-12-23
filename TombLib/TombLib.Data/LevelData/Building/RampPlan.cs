#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>Stairs or a slope that <see cref="RampPlanner"/> planned over an area of a room. Heights are world units relative to the room.</summary>
/// <param name="Floor">The new floors of the area.</param>
/// <param name="Kind">What the ramp is.</param>
/// <param name="Up">The direction in which the ramp rises.</param>
/// <param name="Rows">The number of rows of sectors along the ramp: a step each for stairs.</param>
/// <param name="RisePerRow">How much each row rises: the height of a step, or the rise of the slope over one sector.</param>
/// <param name="Base">The height that the ramp starts from: the floor before the first step, or the low edge of the slope.</param>
/// <param name="Top">The height of the last step, or of the high edge of the slope.</param>
/// <param name="ApproachFloor">The highest floor corner on the edge just before the first row, or <see langword="null"/> when a wall or the border is there.</param>
/// <param name="ExitFloor">The highest floor corner on the edge just past the last row, or <see langword="null"/> when a wall or the border is there.</param>
/// <param name="LeastClearance">The least room between the new floor and the ceiling over the area.</param>
/// <param name="Notes">What Lara meets at the ends of the ramp and what else the agent should know, in words; empty when nothing.</param>
public sealed record RampPlan(
    FloorPlan Floor,
    RampKind Kind,
    Direction Up,
    int Rows,
    int RisePerRow,
    int Base,
    int Top,
    int? ApproachFloor,
    int? ExitFloor,
    int LeastClearance,
    IReadOnlyList<string> Notes);
