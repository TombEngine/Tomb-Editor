#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The texture info lookup of the TombEngine compiler, which compares squared distances: the four corners of a quad match when the sum of their
/// squared distances is within the squared margin, so the margin is shared by all corners; each corner of a triangle must be within the margin on its
/// own.
/// </summary>
internal sealed class TombEngineTexInfoLookupRules : TexInfoLookupRules
{
    /// <inheritdoc/>
    /// <remarks>
    /// Two texture files with the same picture are not the same texture, but each of them is the same as a copy of the picture without a path. So the areas
    /// of both files can meet in one parent area, and the order of the children decides between them. Another order changes level files.
    /// </remarks>
    public override bool TakesInBackwards
        => true;

    public override bool IsSameTexture(Texture first, Texture second)
    {
        if (ReferenceEquals(first, second))
            return true;

        if (!string.IsNullOrEmpty(first.AbsolutePath) && !string.IsNullOrEmpty(second.AbsolutePath))
            return string.Equals(first.AbsolutePath, second.AbsolutePath, StringComparison.OrdinalIgnoreCase);

        return (first, second) switch
        {
            (TextureHashed firstHashed, TextureHashed secondHashed) => firstHashed.Hash == secondHashed.Hash,
            (TextureHashed, _) or (_, TextureHashed) => false,
            _ => first.GetHashCode() == second.GetHashCode()
        };
    }

    private protected override bool CornersMatch(ReadOnlySpan<Vector2> existing, ReadOnlySpan<Vector2> incoming, int shift, float margin)
    {
        float marginSquared = margin * margin;

        if (existing.Length == 4)
        {
            float sum = 0.0f;

            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 first = existing[corner];
                Vector2 second = incoming[(corner + shift) & 3];

                float dx = first.X - second.X;
                float dy = first.Y - second.Y;

                sum += dx * dx + dy * dy;
            }

            return sum <= marginSquared;
        }

        for (int corner = 0; corner < existing.Length; corner++)
        {
            Vector2 first = existing[corner];
            Vector2 second = incoming[(corner + shift) % existing.Length];

            float dx = first.X - second.X;
            float dy = first.Y - second.Y;

            if ((dx * dx + dy * dy) > marginSquared)
                return false;
        }

        return true;
    }
}
