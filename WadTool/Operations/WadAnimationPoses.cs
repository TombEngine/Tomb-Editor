#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace WadTool.Operations;

/// <summary>
/// What an edit of an animation needs from the skeleton and the meshes of its moveable: the bounding boxes of its poses and the pairs of its left and right bones, as the animation editor
/// finds them.
/// </summary>
internal static class WadAnimationPoses
{
    /// <summary>Gets the moveable whose meshes a moveable shows: its skin in the catalog of the game version (Lara), or itself.</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The skin, or <paramref name="moveable"/> when it has none in the wad.</returns>
    public static WadMoveable GetSkin(Wad2 wad, WadMoveable moveable)
    {
        var id = new WadMoveableId(TrCatalog.GetMoveableSkin(wad.GameVersion, moveable.Id.TypeId));

        // The moveable itself can be a version that the wad does not hold.
        return id != moveable.Id && wad.Moveables.TryGetValue(id, out var skin) ? skin : moveable;
    }

    /// <summary>Calculates the bounding boxes of key frames: the smallest box around the meshes of the bones in the pose of each.</summary>
    /// <param name="wad">The wad of the moveable, which may hold its skin.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="keyFrames">The key frames, with a rotation for every bone.</param>
    /// <param name="bones">The bones whose meshes count, or <see langword="null"/> for all.</param>
    /// <returns>The box of each key frame; an empty one when the meshes have no vertices.</returns>
    public static IReadOnlyList<BoundingBox> CalculateBoxes(Wad2 wad, WadMoveable moveable, IReadOnlyList<WadKeyFrame> keyFrames, IReadOnlyCollection<int>? bones)
        => CalculateBoxes(moveable, GetSkin(wad, moveable), keyFrames, bones);

    /// <summary>Calculates the bounding boxes of key frames around the meshes of a given skin.</summary>
    /// <param name="moveable">The moveable, whose skeleton poses the meshes.</param>
    /// <param name="shown">The moveable whose meshes count.</param>
    /// <param name="keyFrames">The key frames, with a rotation for every bone.</param>
    /// <param name="bones">The bones whose meshes count, or <see langword="null"/> for all.</param>
    /// <returns>The box of each key frame; an empty one when the meshes have no vertices.</returns>
    public static IReadOnlyList<BoundingBox> CalculateBoxes(WadMoveable moveable, WadMoveable shown, IReadOnlyList<WadKeyFrame> keyFrames, IReadOnlyCollection<int>? bones)
    {
        var pose = CreatePose(moveable);
        var skin = CreatePose(shown);

        // A skin with more meshes than the moveable has bones has no pose for the others.
        List<int> meshes = [.. Enumerable.Range(0, Math.Min(pose.Bones.Count, skin.Meshes.Count)).Where(bone => bones is null || bones.Contains(bone))];

        return [.. keyFrames.Select(Calculate)];

        BoundingBox Calculate(WadKeyFrame keyFrame)
        {
            var posed = KeyFrame.FromWad(keyFrame, moveable.Bones.Count);

            pose.BuildAnimationPose(posed);

            return posed.CalculateBoundingBox(pose, skin, meshes);
        }
    }

    /// <summary>Finds the left and right bones that belong together, by their places in the skeleton.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="flipsDepth">Whether the model stands across, so that its left and right are along the depth axis (<see cref="TombLib.Wad.AnimationEditing.KeyFrameEdits.MirrorFlipsDepth"/>).</param>
    /// <returns>The pairs; a bone without a partner has <c>-1</c> as its second index.</returns>
    public static IReadOnlyList<int[]> GetBonePairs(WadMoveable moveable, bool flipsDepth)
        => CreatePose(moveable).GetBonePairs(flipsDepth);

    // The pose of the skeleton alone: the animations of the moveable are not read.
    private static AnimationPose CreatePose(WadMoveable moveable)
    {
        var skeleton = new WadMoveable(moveable.Id);

        skeleton.Bones.AddRange(moveable.Bones);

        return new AnimationPose(skeleton, false);
    }
}
