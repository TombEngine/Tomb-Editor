#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;

namespace WadTool.Operations;

/// <summary>Makes copies of moveables and statics whose parts have a scale. The movement of the animations stays, because it can have factors of its own.</summary>
internal static class WadModelScaling
{
    /// <summary>Makes a scaled copy of a static: its mesh, its boxes and its lights.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <param name="limits">The factors and what they must not pass.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">A part gets too large.</exception>
    public static WadStatic Scale(WadStatic wadStatic, WadResizeLimits limits)
    {
        limits.Require(wadStatic.Mesh);
        limits.Require(wadStatic.VisibilityBox, "visibility box");
        limits.Require(wadStatic.CollisionBox, "collision box");

        var copy = WadObjectEdits.CopyStatic(wadStatic);
        float mean = ScaleFactors.GetMean(limits.Factors);

        copy.Mesh = Scale(wadStatic.Mesh, limits.Factors);
        copy.VisibilityBox = Scale(wadStatic.VisibilityBox, limits.Factors);
        copy.CollisionBox = Scale(wadStatic.CollisionBox, limits.Factors);
        copy.Lights = [.. wadStatic.Lights.Select(light => new WadLight(light.Position * limits.Factors, light.Radius * mean, light.Intensity))];

        return copy;
    }

    /// <summary>Makes a scaled copy of a moveable: its meshes, its joints, and the positions and boxes of its key frames.</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="limits">The factors and what they must not pass.</param>
    /// <returns>The copy, whose animations are copies too.</returns>
    /// <exception cref="ArgumentException">A part gets too large.</exception>
    public static WadMoveable Scale(Wad2 wad, WadMoveable moveable, WadResizeLimits limits)
    {
        foreach (var mesh in moveable.Bones.Select(static bone => bone.Mesh))
            limits.Require(mesh);

        foreach (var bone in moveable.Bones)
            limits.Require(bone.Translation, "joint \"" + bone.Name + "\"");

        var copy = WadObjectEdits.CopyMoveable(moveable);

        // Bones that share a mesh go on sharing it.
        var meshes = new Dictionary<WadMesh, WadMesh>(ReferenceEqualityComparer.Instance);

        for (int i = 0; i < copy.Bones.Count; i++)
        {
            var bone = WadObjectEdits.CopyBone(copy.Bones[i]);

            if (!meshes.TryGetValue(bone.Mesh, out var mesh))
                meshes.Add(bone.Mesh, mesh = Scale(bone.Mesh, limits.Factors));

            bone.Mesh = mesh;
            bone.Translation *= limits.Factors;
            bone.AbsoluteTranslation *= limits.Factors;
            copy.Bones[i] = bone;
        }

        if (moveable.Skin is { } skin)
        {
            limits.Require(skin);
            copy.Skin = Scale(skin, limits.Factors);
        }

        for (int i = 0; i < copy.Animations.Count; i++)
        {
            var animation = moveable.Animations[i].Clone();

            foreach (var keyFrame in animation.KeyFrames)
            {
                limits.Require(keyFrame.Offset, "position of a key frame of \"" + animation.Name + "\"");
                keyFrame.Offset *= limits.Factors;
            }

            ScaleBoxes(wad, moveable, moveable.Animations[i], copy, animation, limits);
            copy.Animations[i] = animation;
        }

        return copy;
    }

    /// <summary>Makes a scaled copy of a mesh.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="factors">The factors.</param>
    /// <returns>The copy.</returns>
    public static WadMesh Scale(WadMesh mesh, Vector3 factors)
    {
        var copy = mesh.Clone();

        new MeshTransform(factors, Vector3.Zero, Vector3.Zero).Apply(copy);

        return copy;
    }

    /// <summary>Makes a wad of the same game without objects, for calculations with an object that is not in the wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <returns>The empty wad.</returns>
    public static Wad2 WithoutObjects(Wad2 wad)
        => new() { GameVersion = wad.GameVersion };

    private static BoundingBox Scale(BoundingBox box, Vector3 factors)
        => new(box.Minimum * factors, box.Maximum * factors);

    // A box that was calculated from the pose is calculated again, because the pose of turned parts does not stretch like a box. One that somebody set gets the factors, and so do all when the
    // factors are the same, which a pose follows.
    private static void ScaleBoxes(Wad2 wad, WadMoveable moveable, WadAnimation animation, WadMoveable scaled, WadAnimation scaledAnimation, WadResizeLimits limits)
    {
        bool canCalculate = !ScaleFactors.IsUniform(limits.Factors)
            && animation.KeyFrames.TrueForAll(keyFrame => keyFrame.Angles.Count == moveable.Bones.Count)
            && WadAnimationPoses.GetSkin(wad, moveable).Id == moveable.Id;

        // The wad can hold the moveable in another size, so it must not be asked for the skin of this one.
        var empty = WithoutObjects(wad);
        var calculated = canCalculate ? WadAnimationPoses.CalculateBoxes(empty, moveable, animation.KeyFrames, null) : null;
        var calculatedAgain = canCalculate ? WadAnimationPoses.CalculateBoxes(empty, scaled, scaledAnimation.KeyFrames, null) : null;

        for (int i = 0; i < scaledAnimation.KeyFrames.Count; i++)
        {
            var box = animation.KeyFrames[i].BoundingBox;
            bool isCalculated = calculated is not null && IsNear(box, calculated[i]);

            if (!isCalculated)
                limits.Require(box, "collision box of a key frame of \"" + animation.Name + "\"");

            scaledAnimation.KeyFrames[i].BoundingBox = isCalculated ? calculatedAgain![i] : Scale(box, limits.Factors);
        }
    }

    private static bool IsNear(BoundingBox first, BoundingBox second)
        => IsNear(first.Minimum, second.Minimum) && IsNear(first.Maximum, second.Maximum);

    // The games store whole units.
    private static bool IsNear(Vector3 first, Vector3 second)
        => Vector3.Abs(first - second) is { X: <= 1.0f, Y: <= 1.0f, Z: <= 1.0f };
}
