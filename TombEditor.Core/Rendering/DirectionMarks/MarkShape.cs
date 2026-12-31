using System.Collections.Generic;
using System.Numerics;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>
/// A flat mark, made of parts without a hollow side. X goes along the mark and Y across it. The parts of the edge are larger than the ones of the inside and lie below them, so only a narrow rim of
/// them is seen.
/// </summary>
/// <param name="Inside">The corners of each part of the inside.</param>
/// <param name="Edge">The corners of each part of the edge. They do not cover each other.</param>
internal sealed record MarkShape(IReadOnlyList<IReadOnlyList<Vector2>> Inside, IReadOnlyList<IReadOnlyList<Vector2>> Edge)
{
    /// <summary>The length of an arrow that has the room for it, in world units.</summary>
    public const float ArrowLength = 512.0f;

    /// <summary>The least length of an arrow: its head and a short piece of its line.</summary>
    public const float LeastArrowLength = HeadLength + 56.0f;

    /// <summary>The half of the width of the head of an arrow, with its edge.</summary>
    public const float ArrowReach = HeadHalfWidth + EdgeWidth;

    /// <summary>The width of a bar.</summary>
    public const float BarWidth = 28.0f;

    // The proportions of the arrow heads of the trigger links: 14 long, 10 wide, on a line of 2.
    private const float HeadLength = 154.0f;
    private const float HeadHalfWidth = 55.0f;
    private const float LineHalfWidth = 11.0f;
    private const float EdgeWidth = 5.0f;

    /// <summary>Makes an arrow that starts at 0 and points along X.</summary>
    /// <param name="length">The length.</param>
    /// <returns>The arrow.</returns>
    public static MarkShape CreateArrow(float length)
    {
        float neck = length - HeadLength;

        // The rim of the head is as wide beside its slanted sides as behind it.
        float slant = new Vector2(HeadLength, HeadHalfWidth).Length();
        float headGrowth = EdgeWidth * slant / HeadLength;
        float tipGrowth = EdgeWidth * slant / HeadHalfWidth;
        float wide = HeadHalfWidth + headGrowth + (EdgeWidth * HeadHalfWidth / HeadLength);

        return new MarkShape(
            [CreateRectangle(0.0f, neck, LineHalfWidth), CreateHead(neck, length, HeadHalfWidth)],
            [CreateRectangle(-EdgeWidth, neck - EdgeWidth, LineHalfWidth + EdgeWidth), CreateHead(neck - EdgeWidth, length + tipGrowth, wide)]);
    }

    /// <summary>Makes a bar that starts at 0 and goes along X, with its middle at Y = 0.</summary>
    /// <param name="length">The length.</param>
    /// <returns>The bar.</returns>
    public static MarkShape CreateBar(float length)
        => new([CreateRectangle(0.0f, length, BarWidth * 0.5f)], [CreateRectangle(-EdgeWidth, length + EdgeWidth, (BarWidth * 0.5f) + EdgeWidth)]);

    private static Vector2[] CreateRectangle(float start, float end, float halfWidth)
        => [new(start, -halfWidth), new(end, -halfWidth), new(end, halfWidth), new(start, halfWidth)];

    private static Vector2[] CreateHead(float start, float tip, float halfWidth)
        => [new(start, -halfWidth), new(tip, 0.0f), new(start, halfWidth)];
}
