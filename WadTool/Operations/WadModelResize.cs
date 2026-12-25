#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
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
    // The levels of the games hold vertices, joints, boxes, speeds and positions in 16 bits.
    private const float Limit = WadKeyFrameEdits.MaxCoordinate;

    /// <summary>Makes a resized copy of an object.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="factors">The factors along X, Y and Z, each greater than zero.</param>
    /// <param name="movement">Whether the speeds, the jumps and the moves of the animations get the factors too.</param>
    /// <returns>The copy, or <see langword="null"/> when all factors are 1.</returns>
    /// <exception cref="ArgumentException">The object is a sprite sequence, a factor is not a number above zero, or the object would leave the range of the files of the games.</exception>
    public static IWadObject? Resize(Wad2 wad, IWadObject wadObject, Vector3 factors, bool movement)
    {
        RequireFactors(factors);

        if (wadObject is not (WadStatic or WadMoveable))
            throw new ArgumentException("Only moveables and statics can be resized.");

        if (factors == Vector3.One)
            return null;

        return wadObject is WadStatic wadStatic ? Resize(wadStatic, factors) : Resize(wad, (WadMoveable)wadObject, factors, movement);
    }

    /// <summary>Gets the size that an object gets, as the game shows it at first.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable, which stands in its first key frame, or the static.</param>
    /// <param name="factors">The factors.</param>
    /// <returns>The width, the height and the depth in world units; zero without vertices.</returns>
    /// <exception cref="ArgumentException">A factor is not a number above zero, or a mesh or a joint would leave the range of the files of the games.</exception>
    public static Vector3 GetSize(Wad2 wad, IWadObject wadObject, Vector3 factors)
    {
        // The animations are left out: a large model has thousands of key frames.
        var model = wadObject is WadMoveable moveable ? CreateFirstPose(wad, moveable) : wadObject;
        var resized = Resize(WithoutObjects(wad), model, factors, false) ?? model;
        BoundingBox box = default;

        if (resized is WadMoveable { Bones.Count: > 0 } posed && posed.Meshes.Exists(static mesh => mesh.VertexPositions.Count > 0))
            box = WadAnimationPoses.CalculateBoxes(WithoutObjects(wad), posed, posed.Animations[0].KeyFrames, null)[0];
        else if (resized is WadStatic { Mesh.VertexPositions.Count: > 0 } wadStatic)
            box = wadStatic.Mesh.CalculateBoundingBox();

        return Vector3.Abs(box.Maximum - box.Minimum);
    }

    /// <summary>Lists what the user should know about a resize, in one sentence each.</summary>
    /// <param name="wad">The wad of the object.</param>
    /// <param name="wadObject">The moveable or the static.</param>
    /// <param name="factors">The factors.</param>
    /// <returns>The sentences; empty when there is nothing to tell.</returns>
    public static IReadOnlyList<string> Describe(Wad2 wad, IWadObject wadObject, Vector3 factors)
    {
        List<string> notes = [];

        if (wadObject is not WadMoveable moveable)
            return notes;

        if (!ScaleFactors.IsUniform(factors) && HasTurnedBones(moveable))
            notes.Add("Turned parts of this model stretch along their own axes, so its poses can look different.");

        if (!ReferenceEquals(WadAnimationPoses.GetSkin(wad, moveable), moveable))
            notes.Add("Its skin is a moveable of its own: resize that one by the same factors.");

        return notes;
    }

    // The moveable with the meshes that the game shows, in its first key frame.
    private static WadMoveable CreateFirstPose(Wad2 wad, WadMoveable moveable)
    {
        var keyFrame = moveable.Animations.Find(static animation => animation.KeyFrames.Count > 0)?.KeyFrames[0];
        var skin = WadAnimationPoses.GetSkin(wad, moveable);
        var animation = new WadAnimation();
        var pose = new WadMoveable(moveable.Id);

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

    private static WadStatic Resize(WadStatic wadStatic, Vector3 factors)
    {
        Require(wadStatic.Mesh, factors);
        Require(wadStatic.VisibilityBox, factors, "visibility box");
        Require(wadStatic.CollisionBox, factors, "collision box");

        var copy = WadObjectEdits.CopyStatic(wadStatic);
        float mean = ScaleFactors.GetMean(factors);

        copy.Mesh = Resize(wadStatic.Mesh, factors);
        copy.VisibilityBox = Resize(wadStatic.VisibilityBox, factors);
        copy.CollisionBox = Resize(wadStatic.CollisionBox, factors);
        copy.Lights = [.. wadStatic.Lights.Select(light => new WadLight(light.Position * factors, light.Radius * mean, light.Intensity))];

        return copy;
    }

    private static WadMoveable Resize(Wad2 wad, WadMoveable moveable, Vector3 factors, bool movement)
    {
        foreach (var mesh in moveable.Bones.Select(static bone => bone.Mesh))
            Require(mesh, factors);

        foreach (var bone in moveable.Bones)
            Require(bone.Translation, factors, "joint \"" + bone.Name + "\"");

        var copy = WadObjectEdits.CopyMoveable(moveable);

        // Bones that share a mesh go on sharing it.
        var meshes = new Dictionary<WadMesh, WadMesh>(ReferenceEqualityComparer.Instance);

        for (int i = 0; i < copy.Bones.Count; i++)
        {
            var bone = WadObjectEdits.CopyBone(copy.Bones[i]);

            if (!meshes.TryGetValue(bone.Mesh, out var mesh))
                meshes.Add(bone.Mesh, mesh = Resize(bone.Mesh, factors));

            bone.Mesh = mesh;
            bone.Translation *= factors;
            bone.AbsoluteTranslation *= factors;
            copy.Bones[i] = bone;
        }

        if (moveable.Skin is { } skin)
        {
            Require(skin, factors);
            copy.Skin = Resize(skin, factors);
        }

        for (int i = 0; i < copy.Animations.Count; i++)
        {
            var animation = moveable.Animations[i].Clone();

            Resize(animation, factors, movement);
            ResizeBoxes(wad, moveable, moveable.Animations[i], copy, animation, factors);
            copy.Animations[i] = animation;
        }

        return copy;
    }

    private static WadMesh Resize(WadMesh mesh, Vector3 factors)
    {
        var copy = mesh.Clone();

        new MeshTransform(factors, Vector3.Zero, Vector3.Zero).Apply(copy);

        return copy;
    }

    private static BoundingBox Resize(BoundingBox box, Vector3 factors)
        => new(box.Minimum * factors, box.Maximum * factors);

    private static void Resize(WadAnimation animation, Vector3 factors, bool movement)
    {
        foreach (var keyFrame in animation.KeyFrames)
        {
            Require(keyFrame.Offset, factors, "position of a key frame of \"" + animation.Name + "\"");
            keyFrame.Offset *= factors;
        }

        if (!movement)
            return;

        // The velocities go forward and sideways, and a jump goes forward and up.
        Require(new Vector3(animation.StartLateralVelocity, 0.0f, animation.StartVelocity), factors, "start velocity of \"" + animation.Name + "\"");
        Require(new Vector3(animation.EndLateralVelocity, 0.0f, animation.EndVelocity), factors, "end velocity of \"" + animation.Name + "\"");

        animation.StartVelocity *= factors.Z;
        animation.EndVelocity *= factors.Z;
        animation.StartLateralVelocity *= factors.X;
        animation.EndLateralVelocity *= factors.X;

        foreach (var command in animation.AnimCommands)
        {
            if (command.PositionBased)
            {
                Require(new Vector3(command.Parameter1, command.Parameter2, command.Parameter3), factors, "command \"" + command + "\"");

                command.Parameter1 = Scale(command.Parameter1, factors.X);
                command.Parameter2 = Scale(command.Parameter2, factors.Y);
                command.Parameter3 = Scale(command.Parameter3, factors.Z);
            }
            else if (command.VelocityBased)
            {
                Require(new Vector3(0.0f, command.Parameter2, command.Parameter1), factors, "command \"" + command + "\"");

                command.Parameter1 = Scale(command.Parameter1, factors.Z);
                command.Parameter2 = Scale(command.Parameter2, factors.Y);
            }
        }
    }

    // A box that was calculated from the pose is calculated again, because the pose of turned parts does not stretch like a box. One that somebody set gets the factors, and so do all when the
    // factors are the same, which a pose follows.
    private static void ResizeBoxes(Wad2 wad, WadMoveable moveable, WadAnimation animation, WadMoveable resized, WadAnimation resizedAnimation, Vector3 factors)
    {
        bool canCalculate = !ScaleFactors.IsUniform(factors)
            && animation.KeyFrames.TrueForAll(keyFrame => keyFrame.Angles.Count == moveable.Bones.Count)
            && ReferenceEquals(WadAnimationPoses.GetSkin(wad, moveable), moveable);

        var calculated = canCalculate ? WadAnimationPoses.CalculateBoxes(wad, moveable, animation.KeyFrames, null) : null;

        // The wad still has the moveable in its old size, so it must not be asked for the skin of the new one.
        var calculatedAgain = canCalculate ? WadAnimationPoses.CalculateBoxes(WithoutObjects(wad), resized, resizedAnimation.KeyFrames, null) : null;

        for (int i = 0; i < resizedAnimation.KeyFrames.Count; i++)
        {
            var box = animation.KeyFrames[i].BoundingBox;
            bool isCalculated = calculated is not null && IsNear(box, calculated[i]);

            if (!isCalculated)
                Require(box, factors, "collision box of a key frame of \"" + animation.Name + "\"");

            resizedAnimation.KeyFrames[i].BoundingBox = isCalculated ? calculatedAgain![i] : Resize(box, factors);
        }
    }

    private static Wad2 WithoutObjects(Wad2 wad)
        => new() { GameVersion = wad.GameVersion };

    private static bool IsNear(BoundingBox first, BoundingBox second)
        => IsNear(first.Minimum, second.Minimum) && IsNear(first.Maximum, second.Maximum);

    // The games store whole units.
    private static bool IsNear(Vector3 first, Vector3 second)
        => Vector3.Abs(first - second) is { X: <= 1.0f, Y: <= 1.0f, Z: <= 1.0f };

    private static bool HasTurnedBones(WadMoveable moveable)
        => moveable.Animations.Exists(static animation => animation.KeyFrames.Exists(static keyFrame => keyFrame.Angles.Exists(static angle =>
            IsTurned(angle.Rotations.X) || IsTurned(angle.Rotations.Y) || IsTurned(angle.Rotations.Z))));

    private static bool IsTurned(float degrees)
        => MathF.Abs(degrees - (MathF.Round(degrees / 360.0f) * 360.0f)) > 0.1f;

    private static short Scale(short value, float factor)
        => (short)Math.Clamp(MathF.Round(value * factor), short.MinValue, short.MaxValue);

    private static void RequireFactors(Vector3 factors)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            if (!float.IsFinite(factors[axis]) || factors[axis] <= 0.0f)
                throw new ArgumentException("The factor along " + "XYZ"[axis] + " must be a number above 0, not " + Text(factors[axis]) + ".");
        }
    }

    private static void Require(WadMesh mesh, Vector3 factors)
    {
        if (mesh.VertexPositions.Count > 0)
            Require(mesh.CalculateBoundingBox(), factors, "mesh \"" + mesh.Name + "\"");
    }

    private static void Require(BoundingBox box, Vector3 factors, string what)
        => Require(Vector3.Max(Vector3.Abs(box.Minimum), Vector3.Abs(box.Maximum)), factors, what);

    private static void Require(Vector3 value, Vector3 factors, string what)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            float size = MathF.Abs(value[axis]);

            // An object of Tomb Engine that is too large already may still get smaller.
            if (size * factors[axis] <= Limit || factors[axis] <= 1.0f)
                continue;

            string largest = size >= Limit ? "It cannot get larger." : "The largest factor that fits is " + Text(MathF.Floor(Limit / size * 100.0f) / 100.0f) + ".";

            throw new ArgumentException("The factor " + Text(factors[axis]) + " along " + "XYZ"[axis] + " is too large: the " + what + " would reach " + Text(MathF.Round(size * factors[axis]))
                + ", and the files of the games hold up to " + Text(Limit) + ". " + largest);
        }
    }

    private static string Text(float value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);
}
