#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// How a tile is laid down: mirrored from left to right or not, then turned clockwise by quarter turns. On a face that shows a texture upright these are the quarter turns and the
/// mirror of <c>textures.apply</c>, which turn and mirror the texture as the Rotate texture and Mirror texture commands of the editor do.
/// </summary>
/// <param name="QuarterTurns">The clockwise quarter turns, from 0 to 3, applied after the mirror.</param>
/// <param name="Mirror">Whether the tile is mirrored from left to right first.</param>
public readonly record struct TileOrientation(int QuarterTurns, bool Mirror)
{
    /// <summary>Gets the eight orientations: the four turns without the mirror, then the four with it.</summary>
    public static IReadOnlyList<TileOrientation> All { get; } =
    [
        new(0, false), new(1, false), new(2, false), new(3, false),
        new(0, true), new(1, true), new(2, true), new(3, true)
    ];

    /// <summary>Gets whether the tile is laid as it is: no turn and no mirror.</summary>
    public bool IsIdentity
        => (QuarterTurns & 3) == 0 && !Mirror;

    /// <summary>
    /// Maps a pixel of the laid tile to the pixel of the tile that it shows.
    /// </summary>
    /// <param name="x">The column of the pixel in the laid tile, from 0 at the left.</param>
    /// <param name="y">The row of the pixel in the laid tile, from 0 at the top.</param>
    /// <param name="size">The edge of the square tile, in pixels.</param>
    /// <returns>The column and the row of the pixel in the tile as it is in the texture.</returns>
    public (int X, int Y) ToSource(int x, int y, int size)
    {
        int last = size - 1;

        // A clockwise quarter turn takes (x, y) to (last - y, x); each step here takes one back.
        for (int turn = 0; turn < (QuarterTurns & 3); turn++)
            (x, y) = (y, last - x);

        return Mirror ? (last - x, y) : (x, y);
    }
}
