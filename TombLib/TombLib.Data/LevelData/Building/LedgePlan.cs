#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Building;

/// <summary>A ledge (a raised block of floor) that <see cref="HeightBlockPlanner"/> planned in an area of a room. Heights are world units relative to the room.</summary>
/// <param name="Floor">The new floors of the area.</param>
/// <param name="Reference">The height that the ledge is measured from: the lowest floor corner around the area, or of the area when no open floor is around it.</param>
/// <param name="Top">The height of the flat top of the ledge.</param>
/// <param name="Clearance">The least room between the top and the ceiling over the area.</param>
/// <param name="Crawl">Whether Lara has to crawl on top, the room there being less than her headroom.</param>
/// <param name="GetUp">What getting from the lowest floor around the ledge onto the top is for Lara.</param>
/// <param name="Notes">What else the agent should know, in words; empty when nothing.</param>
public sealed record LedgePlan(
    FloorPlan Floor,
    int Reference,
    int Top,
    int Clearance,
    bool Crawl,
    FloorChange GetUp,
    IReadOnlyList<string> Notes);
