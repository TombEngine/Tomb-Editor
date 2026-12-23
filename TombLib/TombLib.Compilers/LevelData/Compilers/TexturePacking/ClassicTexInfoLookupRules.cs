#nullable enable

using System;
using System.Numerics;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The texture info lookup of the classic compiler: two corners match when they are within the margin on each axis, so the margin is a square around
/// each corner.
/// </summary>
internal sealed class ClassicTexInfoLookupRules : TexInfoLookupRules
{
    private protected override bool CornersMatch(ReadOnlySpan<Vector2> existing, ReadOnlySpan<Vector2> incoming, int shift, float margin)
    {
        for (int corner = 0; corner < existing.Length; corner++)
        {
            Vector2 other = incoming[(corner + shift) % incoming.Length];

            if (!MathC.WithinEpsilon(existing[corner].X, other.X, margin) || !MathC.WithinEpsilon(existing[corner].Y, other.Y, margin))
                return false;
        }

        return true;
    }
}
