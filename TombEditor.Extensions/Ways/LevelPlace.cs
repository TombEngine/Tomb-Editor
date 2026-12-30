using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// A sector as a place to stand.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="X">The sector along X, as in <see cref="LevelSector.X"/>.</param>
/// <param name="Z">The sector along Z.</param>
[Experimental(ExperimentalTypes.Ways)]
public readonly record struct LevelPlace(RoomId Room, int X, int Z);
