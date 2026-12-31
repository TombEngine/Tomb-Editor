#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.Wad.ModelEditing;

namespace WadTool.Operations;

/// <summary>
/// Resizes a moveable or a static by a factor along each of its axes. A part of a moveable is scaled along its own axes, and so is the place of the parts that hang on it, so the parts stay
/// together in every pose.
/// </summary>
/// <remarks>Every resize makes a new instance of the object (<see cref="WadObjectEdits"/>); the meshes that other objects share with it stay as they are there.</remarks>
internal static class WadModelResize
{
    /// <summary>Makes a resized copy of an object, which remembers its scale unless it has its original size again.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="factors">The factors along X, Y and Z, each greater than zero.</param>
    /// <param name="movement">Whether the speeds, the jumps and the moves of the animations get the factors too.</param>
    /// <param name="ofOriginal">
    /// Whether the factors count from the original size of the object instead of its present one, so that 1 gives the original back. Without <paramref name="movement"/> its movement then is the
    /// original one too.
    /// </param>
    /// <returns>The copy, or <see langword="null"/> when nothing changes.</returns>
    /// <exception cref="ArgumentException">The object is a sprite sequence, a factor is not a number above zero, or the object would leave the range of the files of the games.</exception>
    public static IWadObject? Resize(Wad2 wad, IWadObject wadObject, Vector3 factors, bool movement, bool ofOriginal = false)
    {
        WadResizeLimits.RequireFactors(factors);

        if (wadObject is not (WadStatic or WadMoveable))
            throw new ArgumentException("Only moveables and statics can be resized.");

        var note = ScaleFingerprint.GetNote(wadObject);
        var before = (Size: note?.Factors ?? Vector3.One, Movement: note?.MovementFactors ?? Vector3.One);
        var after = before;

        if (ofOriginal)
            after = (factors, movement && wadObject is WadMoveable ? factors : Vector3.One);
        else
            after = (ScaleFactors.Combine(before.Size, factors), movement && wadObject is WadMoveable ? ScaleFactors.Combine(before.Movement, factors) : before.Movement);

        if (after == before)
            return null;

        bool hasChangedParts = ScaleFingerprint.HasChangedParts(wadObject);
        var limits = new WadResizeLimits(after.Size, factors);

        if (wadObject is WadStatic wadStatic)
        {
            var originalStatic = WadScaleMemory.GetOriginal(wadStatic);
            var resizedStatic = WadModelScaling.Scale(originalStatic, limits);

            WadScaleMemory.Remember(originalStatic, resizedStatic, after.Size, hasChangedParts);

            return resizedStatic;
        }

        var moveable = (WadMoveable)wadObject;
        var original = WadScaleMemory.GetOriginal(wad, moveable);
        var resized = WadModelScaling.Scale(wad, original, limits);
        List<float[]> originalMovements = [];

        for (int i = 0; i < resized.Animations.Count; i++)
        {
            originalMovements.Add(WadScaleMemory.GetOriginalMovement(moveable, i));

            if (after.Movement != before.Movement)
                WadAnimationMovement.Set(resized.Animations[i], originalMovements[i], limits with { Factors = after.Movement });
        }

        WadScaleMemory.Remember(original, resized, after.Size, (after.Movement, originalMovements, movement), hasChangedParts);

        return resized;
    }

    /// <summary>Makes what a 3D view shows of an object after a resize to factors of its original size.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable, of which the view shows the first key frame, or the static.</param>
    /// <param name="factors">The factors.</param>
    /// <returns>The resized copy, the object itself when it has this size, or <see langword="null"/> when it does not fit the files of the games.</returns>
    public static IWadObject? TryCreatePreview(Wad2 wad, IWadObject wadObject, Vector3 factors)
    {
        var shown = wadObject;

        // The other key frames are left out: a large model has thousands of them.
        if (wadObject is WadMoveable moveable)
        {
            var copy = new WadMoveable(moveable.Id) { Skin = moveable.Skin, ScaleNote = moveable.ScaleNote };
            copy.Bones.AddRange(moveable.Bones);

            if (moveable.Animations.Count > 0)
            {
                var animation = new WadAnimation();
                animation.KeyFrames.AddRange(moveable.Animations[0].KeyFrames.Take(1));
                copy.Animations.Add(animation);
            }

            shown = copy;
        }

        try
        {
            return Resize(wad, shown, factors, false, ofOriginal: true) ?? wadObject;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Gets the size that an object gets, as the game shows it at first.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable, which stands in its first key frame, or the static.</param>
    /// <param name="factors">The factors.</param>
    /// <param name="ofOriginal">Whether the factors count from the original size of the object instead of its present one.</param>
    /// <returns>The width, the height and the depth in world units; zero without vertices.</returns>
    /// <exception cref="ArgumentException">A factor is not a number above zero, or a mesh or a joint would leave the range of the files of the games.</exception>
    public static Vector3 GetSize(Wad2 wad, IWadObject wadObject, Vector3 factors, bool ofOriginal = false)
    {
        // The animations are left out: a large model has thousands of key frames.
        var model = wadObject is WadMoveable moveable ? CreateFirstPose(wad, moveable) : wadObject;
        var empty = WadModelScaling.WithoutObjects(wad);
        var resized = Resize(empty, model, factors, false, ofOriginal) ?? model;
        BoundingBox box = default;

        if (resized is WadMoveable { Bones.Count: > 0 } posed && posed.Meshes.Exists(static mesh => mesh.VertexPositions.Count > 0))
            box = WadAnimationPoses.CalculateBoxes(empty, posed, posed.Animations[0].KeyFrames, null)[0];
        else if (resized is WadStatic { Mesh.VertexPositions.Count: > 0 } wadStatic)
            box = wadStatic.Mesh.CalculateBoundingBox();

        return Vector3.Abs(box.Maximum - box.Minimum);
    }

    /// <summary>Lists what the user should know about a resize, in one sentence each.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="factors">The factors.</param>
    /// <param name="ofOriginal">Whether the factors count from the original size of the object instead of its present one.</param>
    /// <returns>The sentences; empty when there is nothing to tell.</returns>
    public static IReadOnlyList<string> Describe(Wad2 wad, IWadObject wadObject, Vector3 factors, bool ofOriginal = false)
    {
        List<string> notes = [];

        if (ScaleFingerprint.HasChangedParts(wadObject))
            notes.Add("A part of this model was changed after its last resize, so the original size may not fit that part.");

        if (wadObject is not WadMoveable moveable)
            return notes;

        if (!ofOriginal && moveable.ScaleNote is { } note)
            factors = ScaleFactors.Combine(note.Factors, factors);

        if (!ScaleFactors.IsUniform(factors) && HasTurnedBones(moveable))
            notes.Add("Turned parts of this model stretch along their own axes, so its poses can look different.");

        if (WadAnimationPoses.GetSkin(wad, moveable).Id != moveable.Id)
            notes.Add("Its skin is a moveable of its own: resize that one by the same factors.");

        return notes;
    }

    // The moveable with the meshes that the game shows, in its first key frame.
    private static WadMoveable CreateFirstPose(Wad2 wad, WadMoveable moveable)
    {
        var keyFrame = moveable.Animations.Find(static animation => animation.KeyFrames.Count > 0)?.KeyFrames[0];
        var skin = WadAnimationPoses.GetSkin(wad, moveable);
        var animation = new WadAnimation();
        var pose = new WadMoveable(moveable.Id) { ScaleNote = moveable.ScaleNote is { } note ? new WadScaleNote { Factors = note.Factors } : null };

        animation.KeyFrames.Add(keyFrame is not null && keyFrame.Angles.Count == moveable.Bones.Count ? keyFrame.Clone() : KeyFrameEdits.CreateRestPose(moveable.Bones.Count));
        pose.Animations.Add(animation);

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            var bone = WadObjectEdits.CopyBone(moveable.Bones[i]);

            if (skin.Bones.Count == moveable.Bones.Count)
                bone.Mesh = skin.Bones[i].Mesh;

            pose.Bones.Add(bone);
        }

        return pose;
    }

    private static bool HasTurnedBones(WadMoveable moveable)
        => moveable.Animations.Exists(static animation => animation.KeyFrames.Exists(static keyFrame => keyFrame.Angles.Exists(static angle =>
            IsTurned(angle.Rotations.X) || IsTurned(angle.Rotations.Y) || IsTurned(angle.Rotations.Z))));

    private static bool IsTurned(float degrees)
        => MathF.Abs(degrees - (MathF.Round(degrees / 360.0f) * 360.0f)) > 0.1f;
}
