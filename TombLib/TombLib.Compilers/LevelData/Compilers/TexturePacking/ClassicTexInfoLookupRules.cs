#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The texture info lookup of the classic compiler: two corners match when they are within the margin on each axis, so the margin is a square around
/// each corner.
/// </summary>
internal sealed class ClassicTexInfoLookupRules : TexInfoLookupRules
{
    // The hash of a level texture is that of its path and of the path of its bump map.
    public override bool IsSameTexture(Texture first, Texture second)
        => ReferenceEquals(first, second)
            || (first, second) switch
            {
                (TextureHashed firstHashed, TextureHashed secondHashed) => firstHashed.Hash == secondHashed.Hash,
                (TextureHashed, _) or (_, TextureHashed) => false,
                _ => first.GetHashCode() == second.GetHashCode()
            };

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
