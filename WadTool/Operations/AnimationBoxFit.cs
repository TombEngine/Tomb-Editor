#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.WPF;

namespace WadTool.Operations;

/// <summary>
/// Tells whether the collision boxes in the key frames of a moveable still fit after its meshes were replaced. Nothing calculates them again by itself, because many boxes are made by hand.
/// </summary>
internal static class AnimationBoxFit
{
    // How much worse a side of a box has to fit, a quarter of a click: less is not noticed in the game.
    private const float Tolerance = 64.0f;

    // How far a side of a box can be from the old meshes. The boxes of people are up to 200 units away, those farther away are not made to lie around the meshes, such as the one of a door.
    private const float LargestGap = 256.0f;

    // Lara has 18000 key frames, and one that follows another is much like it, so a part of them, spread over all animations, tells the same in a moment.
    private const int MaxKeyFrames = 1000;

    /// <summary>Describes the boxes that fitted the old meshes and do not fit the new ones, as a text for the user.</summary>
    /// <param name="wad">The wad of the moveable, whose other objects can show its meshes or have the meshes that it shows.</param>
    /// <param name="moveable">The moveable with its new meshes. It can be a copy that is not in the wad.</param>
    /// <param name="oldMeshes">The meshes that the bones had before, in the order of the bones.</param>
    /// <returns>The text, or <see langword="null"/> when no box fits worse than before.</returns>
    public static string? Describe(Wad2 wad, WadMoveable moveable, IReadOnlyList<WadMesh> oldMeshes)
    {
        // Most edits of a mesh do not move its vertices.
        if (moveable.Bones.Select(static bone => bone.Mesh.VertexPositions).Zip(oldMeshes).All(static pair => pair.First.SequenceEqual(pair.Second.VertexPositions)))
            return null;

        if (GetAnimated(wad, moveable) is not { } animated)
            return null;

        var before = new WadMoveable(moveable.Id);
        before.Bones.AddRange(oldMeshes.Select(static mesh => new WadBone { Mesh = mesh }));

        // A key frame that was made for a smaller skeleton has no pose.
        WadKeyFrame[] keyFrames = [.. animated.Animations.SelectMany(static animation => animation.KeyFrames).Where(keyFrame => keyFrame.Angles.Count >= animated.Bones.Count)];
        int step = (keyFrames.Length / MaxKeyFrames) + 1;

        if (!HasMisfit(animated, before, moveable, [.. keyFrames.Where((_, index) => index % step == 0)]))
            return null;

        return string.Format(AppLocalization.Instance["WadTool.AnimationBoxes.MsgOldMesh"], animated.Id.ShortName(wad.GameVersion),
            AppLocalization.Instance["WadTool.AnimationEditor.BoundingBox"], AppLocalization.Instance["WadTool.AnimationEditor.Calculate"]);
    }

    // The moveable whose animations show the meshes: Lara for her skin, and none for a moveable whose meshes the skin hides.
    private static WadMoveable? GetAnimated(Wad2 wad, WadMoveable moveable)
    {
        if (moveable.Id != WadMoveableId.Lara && wad.Moveables.TryGetValue(WadMoveableId.Lara, out var lara) && WadAnimationPoses.GetSkin(wad, lara).Id == moveable.Id)
            return lara;

        return WadAnimationPoses.GetSkin(wad, moveable).Id == moveable.Id ? moveable : null;
    }

    private static bool HasMisfit(WadMoveable animated, WadMoveable before, WadMoveable after, IReadOnlyList<WadKeyFrame> keyFrames)
    {
        var oldBoxes = WadAnimationPoses.CalculateBoxes(animated, before, keyFrames, null);
        var newBoxes = WadAnimationPoses.CalculateBoxes(animated, after, keyFrames, null);

        return Enumerable.Range(0, keyFrames.Count).Any(index => IsMisfit(keyFrames[index].BoundingBox, oldBoxes[index], newBoxes[index]));
    }

    private static bool IsMisfit(BoundingBox box, BoundingBox oldBox, BoundingBox newBox)
    {
        // An empty box is an object without a collision.
        if (box.Minimum == box.Maximum)
            return false;

        float gap = GetLargestGap(box, oldBox);

        return gap <= LargestGap && GetLargestGap(box, newBox) > gap + Tolerance;
    }

    // The largest distance between the same sides of two boxes, whose heights can be in either order.
    private static float GetLargestGap(BoundingBox first, BoundingBox second)
    {
        Vector3 low = Vector3.Abs(Vector3.Min(first.Minimum, first.Maximum) - Vector3.Min(second.Minimum, second.Maximum));
        Vector3 high = Vector3.Abs(Vector3.Max(first.Minimum, first.Maximum) - Vector3.Max(second.Minimum, second.Maximum));
        Vector3 largest = Vector3.Max(low, high);

        return MathF.Max(largest.X, MathF.Max(largest.Y, largest.Z));
    }
}
