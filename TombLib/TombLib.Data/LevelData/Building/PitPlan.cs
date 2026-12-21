#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Building;

/// <summary>A pit that <see cref="HeightBlockPlanner"/> planned in an area of a room. Heights are world units relative to the room.</summary>
/// <param name="Floor">The new floors of the area, with the death flag when the pit kills.</param>
/// <param name="Reference">The height that the depth is measured from: the lowest floor corner around the area, or of the area when no open floor is around it.</param>
/// <param name="Bottom">The height of the flat bottom of the pit.</param>
/// <param name="RimLowest">The lowest floor corner around the pit, or <see langword="null"/> when no open floor is around it.</param>
/// <param name="RimHighest">The highest floor corner around the pit, or <see langword="null"/>.</param>
/// <param name="CanClimbOut">Whether Lara can climb from the bottom onto the lowest floor around the pit.</param>
/// <param name="FallHurts">Whether a fall from the lowest floor around the pit to the bottom hurts Lara.</param>
/// <param name="Deadly">Whether the bottom kills Lara (the death flag of the sectors).</param>
/// <param name="Notes">What else the agent should know, in words; empty when nothing.</param>
public sealed record PitPlan(
    FloorPlan Floor,
    int Reference,
    int Bottom,
    int? RimLowest,
    int? RimHighest,
    bool CanClimbOut,
    bool FallHurts,
    bool Deadly,
    IReadOnlyList<string> Notes);
