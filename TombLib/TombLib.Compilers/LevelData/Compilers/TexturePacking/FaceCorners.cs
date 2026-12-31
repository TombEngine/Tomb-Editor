#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Turns the corners of a face so that its first corner gets the first corner of the texture info it was matched with; this is how the compilers share
/// one texture info between faces whose texture is turned (see <see cref="TexInfoLookupRules.FindRotation"/>).
/// </summary>
internal static class FaceCorners
{
    /// <summary>Turns the corners of a face: each corner takes the place of the one a rotation further on, the last ones wrapping to the front.</summary>
    /// <param name="corners">The corners of the face, for example its vertex indices.</param>
    /// <param name="rotation">The number of corners to turn by.</param>
    /// <returns>The corners in their new order.</returns>
    public static T[] Turn<T>(IReadOnlyList<T> corners, int rotation)
    {
        int count = corners.Count;
        var turned = new T[count];

        for (int i = 0; i < count; i++)
            turned[i] = corners[((i - rotation) % count + count) % count];

        return turned;
    }
}
