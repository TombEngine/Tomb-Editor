#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>What the surface of the water makes of the floor of a sector in a water room just below a dry room.</summary>
/// <param name="Underwater">Whether the floor still counts as under water.</param>
/// <param name="Shallow">Whether the floor is in shallow water.</param>
public readonly record struct WaterSurface(bool Underwater, bool Shallow);
