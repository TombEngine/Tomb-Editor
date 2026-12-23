#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Building;

/// <summary>A portal between two rooms that touch, as <see cref="ContactPlanner"/> planned it. Heights are world heights (Y up, 256 per click).</summary>
/// <param name="Direction">The direction of the portal in the first room: a wall, the floor (the second room is below) or the ceiling (the second room is above).</param>
/// <param name="Area">The sectors of the portal in the first room.</param>
/// <param name="OppositeArea">The sectors of the portal in the second room.</param>
/// <param name="OpeningLowest">For a wall portal, the least height of the opening between the rooms over its rows; for a floor or ceiling portal, the least gap between the floor of the upper room and the ceiling of the lower one over its sectors (0 when they meet).</param>
/// <param name="OpeningHighest">For a wall portal, the greatest height of the opening over its rows; for a floor or ceiling portal, the greatest gap.</param>
/// <param name="Notes">What Lara meets at the portal and what else the agent should know, in words; empty when nothing.</param>
public sealed record ContactPlan(
    PortalDirection Direction,
    RectangleInt2 Area,
    RectangleInt2 OppositeArea,
    int OpeningLowest,
    int OpeningHighest,
    IReadOnlyList<string> Notes);
