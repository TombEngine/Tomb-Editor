using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// A sector as a place to stand.
/// </summary>
/// <param name="Room">The room.</param>
/// <param name="X">The sector along X, as in <see cref="LevelSector.X"/>.</param>
/// <param name="Z">The sector along Z.</param>
[Experimental(ExperimentalTypes.Ways)]
public readonly record struct LevelPlace(RoomId Room, int X, int Z)
{
    /// <summary>
    /// Gets the height of the bridge or the trapdoor that is meant, in units of the level, or <see langword="null"/> for the floor of the sector. A question about Lara takes what is nearest to the height: a bridge or the floor.
    /// Enemies do not look at it.
    /// </summary>
    public int? Height { get; init; }
}
