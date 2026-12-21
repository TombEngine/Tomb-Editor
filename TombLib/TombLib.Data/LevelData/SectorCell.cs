#nullable enable

namespace TombLib.LevelData;

/// <summary>One sector of a <see cref="SectorRegion"/> with the part of it that the region holds.</summary>
/// <param name="Position">The X and the Z of the sector in the room.</param>
/// <param name="Part">The part: <see cref="SectorPart.Whole"/> or a half.</param>
public readonly record struct SectorCell(VectorInt2 Position, SectorPart Part);
