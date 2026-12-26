#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// Tells whether the boxes of the key frames of a moveable still fit after one of its meshes was replaced. The game collides with these boxes and puts a pickup down by them, not by the mesh.
/// </summary>
internal static class AnimationBoxFit
{
    // A quarter of a click: less is seen in no game.
    private const float Tolerance = 64.0f;

    /// <summary>Compares how far the boxes are from the meshes before and after the change.</summary>
    /// <param name="wad">The wad of the moveable, which may hold its skin.</param>
    /// <param name="before">The moveable with its old mesh.</param>
    /// <param name="after">The moveable with its new mesh and the same key frames.</param>
    /// <returns>The warning, or <see langword="null"/> when no box fits worse than it did. Boxes that never lay around the meshes, as those of a door, are no reason for one.</returns>
    public static string? WarningOf(Wad2 wad, WadMoveable before, WadMoveable after)
    {
        WadKeyFrame[] keyFrames = [.. after.Animations.SelectMany(static animation => animation.KeyFrames)];

        if (keyFrames.Length == 0)
            return null;

        IReadOnlyList<BoundingBox> oldBoxes = WadAnimationPoses.CalculateBoxes(wad, before, keyFrames, null);
        IReadOnlyList<BoundingBox> newBoxes = WadAnimationPoses.CalculateBoxes(wad, after, keyFrames, null);

        float[] misfits = [.. keyFrames.Select((keyFrame, index) => (Old: DistanceOf(keyFrame.BoundingBox, oldBoxes[index]), New: DistanceOf(keyFrame.BoundingBox, newBoxes[index])))
            .Where(static distance => distance.New > distance.Old + Tolerance)
            .Select(static distance => distance.New)];

        if (misfits.Length == 0)
            return null;

        return $"The boxes of its animations are still those of the old mesh: in {misfits.Length} of {keyFrames.Length} key frames a side of the box is up to {MathF.Round(misfits.Max())} units away from the new mesh. "
            + "The game collides with the box, and puts a pickup down by it. animation.setBoundingBoxes calculates the boxes again.";
    }

    // The largest distance between the same sides of two boxes, whose heights can be in either order.
    private static float DistanceOf(BoundingBox first, BoundingBox second)
    {
        Vector3 low = Vector3.Abs(Vector3.Min(first.Minimum, first.Maximum) - Vector3.Min(second.Minimum, second.Maximum));
        Vector3 high = Vector3.Abs(Vector3.Max(first.Minimum, first.Maximum) - Vector3.Max(second.Minimum, second.Maximum));
        Vector3 largest = Vector3.Max(low, high);

        return MathF.Max(largest.X, MathF.Max(largest.Y, largest.Z));
    }
}
