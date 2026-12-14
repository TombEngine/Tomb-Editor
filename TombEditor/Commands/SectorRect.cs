#nullable enable

namespace TombEditor.Commands;

/// <summary>A rectangle of sectors in the coordinates of one room: the corners are inclusive, and the sector (0, 0) is the corner of the room that has the lowest X and Z.</summary>
/// <param name="X0">The lowest X of the rectangle.</param>
/// <param name="Z0">The lowest Z of the rectangle.</param>
/// <param name="X1">The highest X of the rectangle.</param>
/// <param name="Z1">The highest Z of the rectangle.</param>
public sealed record SectorRect(int X0, int Z0, int X1, int Z1);
