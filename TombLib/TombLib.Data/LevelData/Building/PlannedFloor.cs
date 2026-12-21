#nullable enable

namespace TombLib.LevelData.Building;

/// <summary>The floor that a building block gives one sector of a room.</summary>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
/// <param name="Corners">The new heights of the corners of its floor, relative to the room.</param>
public sealed record PlannedFloor(int X, int Z, FloorCorners Corners);
