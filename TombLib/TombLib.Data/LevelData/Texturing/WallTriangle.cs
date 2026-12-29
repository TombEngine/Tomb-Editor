#nullable enable

using System;
using System.Numerics;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// The outline of a wall that is a triangle: nearly always an upright edge at one end of the wall, and a tip at the other end (<see cref="HasEdge"/>). The heights run from 0 at the lowest corner to 1 at the highest one.
/// </summary>
/// <param name="HasTipOnLeft">Whether the tip is on the left, as the room shows the wall. It is the first corner of the face then, and otherwise the second one.</param>
/// <param name="Top">The height of the upper end of the edge.</param>
/// <param name="Bottom">The height of the lower end of the edge, which is always the third corner of the face.</param>
/// <param name="Tip">The height of the tip.</param>
public readonly record struct WallTriangle(bool HasTipOnLeft, float Top, float Bottom, float Tip)
{
    /// <summary>Gets whether there is an upright edge. The part of a diagonal wall behind the crossing of two step halves can stand on a level edge instead.</summary>
    public bool HasEdge => Top != Bottom;

    /// <summary>Gets the outline of a wall.</summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="face">The wall, which is a triangle.</param>
    /// <returns>The outline.</returns>
    public static WallTriangle Of(RoomFaces faces, in RoomFace face)
    {
        ReadOnlySpan<float> heights = GetHeights(faces, face);
        Vector3 first = faces.SectorPositionOf(faces.Corner(face, 0));
        Vector3 third = faces.SectorPositionOf(faces.Corner(face, 2));
        bool hasTipOnLeft = first.X != third.X || first.Z != third.Z;

        return hasTipOnLeft ? new WallTriangle(true, heights[1], heights[2], heights[0]) : new WallTriangle(false, heights[0], heights[2], heights[1]);
    }

    /// <summary>Gets the height of each corner of a wall, from 0 at the lowest corner to 1 at the highest one.</summary>
    /// <param name="faces">The faces of the room.</param>
    /// <param name="face">The wall.</param>
    /// <returns>The heights, in the order of the corners.</returns>
    internal static float[] GetHeights(RoomFaces faces, in RoomFace face)
    {
        var heights = new float[faces.CornerCount(face)];
        float lowest = float.MaxValue;
        float highest = float.MinValue;

        for (int i = 0; i < heights.Length; i++)
        {
            heights[i] = faces.SectorPositionOf(faces.Corner(face, i)).Y;
            lowest = Math.Min(lowest, heights[i]);
            highest = Math.Max(highest, heights[i]);
        }

        for (int i = 0; i < heights.Length; i++)
            heights[i] = (heights[i] - lowest) / (highest - lowest);

        return heights;
    }
}
