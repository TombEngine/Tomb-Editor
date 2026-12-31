#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;

namespace WadTool.Operations;

/// <summary>Gives a resized object its original size again, from the factors of its scale note and from the numbers there that no calculation gives back.</summary>
/// <remarks>Every resize starts from what this gives, so many resizes do not add up their rounding.</remarks>
internal static class WadScaleMemory
{
    // The box and the sphere of a mesh.
    private const int BoxLength = 6;
    private const int MeshLength = BoxLength + 4;
    private const int StaticBoxesLength = BoxLength * 2;
    private const int LightLength = 4;

    /// <summary>Makes a copy of a static in its original size.</summary>
    /// <param name="wadStatic">The static.</param>
    /// <returns>The copy, or the static itself when it has no scale note.</returns>
    public static WadStatic GetOriginal(WadStatic wadStatic)
    {
        if (wadStatic.ScaleNote is not { } note)
            return wadStatic;

        var original = WadModelScaling.Scale(wadStatic, GetWayBack(note.Factors));

        original.ScaleNote = null;
        original.Mesh = GetOriginal(wadStatic.Mesh, note, 0);
        SetBoxes(original, Restore(GetBoxes(wadStatic), note.Boxes.ElementAtOrDefault(0), GetBoxFactors(wadStatic, note.Factors)));

        return original;
    }

    /// <summary>Makes a copy of a moveable in its original size. The movement of its animations stays as it is (<see cref="GetOriginalMovement"/>).</summary>
    /// <param name="wad">The wad of the moveable.</param>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The copy, or the moveable itself when it has no scale note.</returns>
    public static WadMoveable GetOriginal(Wad2 wad, WadMoveable moveable)
    {
        if (moveable.ScaleNote is not { } note)
            return moveable;

        var original = WadModelScaling.Scale(wad, moveable, GetWayBack(note.Factors));

        // Bones that share a mesh go on sharing it.
        var meshes = new Dictionary<WadMesh, WadMesh>(ReferenceEqualityComparer.Instance);

        original.ScaleNote = null;

        for (int i = 0; i < original.Bones.Count; i++)
        {
            var bone = original.Bones[i];
            var mesh = moveable.Bones[i].Mesh;

            if (!meshes.TryGetValue(mesh, out var originalMesh))
                meshes.Add(mesh, originalMesh = GetOriginal(mesh, note, i));

            bone.Mesh = originalMesh;
            bone.Translation = ScaleFactors.RemoveRounding(bone.Translation);
            bone.AbsoluteTranslation = ScaleFactors.RemoveRounding(bone.AbsoluteTranslation);
        }

        if (moveable.Skin is { } skin)
            original.Skin = GetOriginal(skin, note, original.Bones.Count);

        for (int i = 0; i < original.Animations.Count; i++)
        {
            var known = note.Boxes.ElementAtOrDefault(i);
            var keyFrames = original.Animations[i].KeyFrames;

            for (int frame = 0; frame < keyFrames.Count; frame++)
            {
                float[] boxes = [.. GetNumbers(keyFrames[frame].BoundingBox).Select(RemoveRounding)];
                float[] current = GetNumbers(moveable.Animations[i].KeyFrames[frame].BoundingBox);

                for (int number = 0; number < BoxLength; number++)
                    boxes[number] = Find(known, (frame * BoxLength) + number, current[number]) ?? boxes[number];

                keyFrames[frame].Offset = ScaleFactors.RemoveRounding(keyFrames[frame].Offset);
                keyFrames[frame].BoundingBox = GetBox(boxes);
            }
        }

        return original;
    }

    /// <summary>Gets the movement of an animation as it was before the resizes: its velocities, then the numbers of its position changes and jumps.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="animation">The index of the animation.</param>
    /// <returns>The numbers, which are no whole ones where a command was edited after a resize.</returns>
    public static float[] GetOriginalMovement(WadMoveable moveable, int animation)
    {
        float[] movement = WadAnimationMovement.Get(moveable.Animations[animation]);

        return moveable.ScaleNote is { } note
            ? Restore(movement, note.Movements.ElementAtOrDefault(animation), WadAnimationMovement.GetFactors(moveable.Animations[animation], note.MovementFactors))
            : movement;
    }

    /// <summary>Remembers the scale of a static.</summary>
    /// <param name="original">The static in its original size.</param>
    /// <param name="scaled">The static that gets the note.</param>
    /// <param name="factors">The factors from the original size.</param>
    /// <param name="hasChangedParts">Whether parts had been changed otherwise before.</param>
    public static void Remember(WadStatic original, WadStatic scaled, Vector3 factors, bool hasChangedParts)
        => scaled.ScaleNote = factors == Vector3.One ? null : new WadScaleNote
        {
            Factors = factors,
            HasChangedParts = hasChangedParts,
            Shape = ScaleFingerprint.Compute(scaled),
            Meshes = [new(GetNumbers(original.Mesh), GetNumbers(scaled.Mesh))],
            Boxes = [new(GetBoxes(original), GetBoxes(scaled))]
        };

    /// <summary>Remembers the scale of a moveable.</summary>
    /// <param name="original">The moveable in its original size.</param>
    /// <param name="scaled">The moveable that gets the note.</param>
    /// <param name="factors">The factors from the original size.</param>
    /// <param name="movement">The factors from the original movement, the original movement of each animation, and whether the resize took it along.</param>
    /// <param name="hasChangedParts">Whether parts had been changed otherwise before.</param>
    public static void Remember(WadMoveable original, WadMoveable scaled, Vector3 factors, (Vector3 Factors, IReadOnlyList<float[]> Originals, bool IsResized) movement, bool hasChangedParts)
        => scaled.ScaleNote = factors == Vector3.One && movement.Factors == Vector3.One ? null : new WadScaleNote
        {
            Factors = factors,
            MovementFactors = movement.Factors,
            ResizedMovement = movement.IsResized,
            HasChangedParts = hasChangedParts,
            Shape = ScaleFingerprint.Compute(scaled),
            Meshes = factors == Vector3.One ? [] : [.. GetMeshes(original).Zip(GetMeshes(scaled), static (first, second) => new WadScaledNumbers(GetNumbers(first), GetNumbers(second)))],
            Movements = movement.Factors == Vector3.One ? [] : [.. movement.Originals.Zip(scaled.Animations, static (first, second) => new WadScaledNumbers(first, WadAnimationMovement.Get(second)))],

            // The same factors along all axes give a box back without the originals, and the boxes of thousands of key frames take their place in the file.
            Boxes = ScaleFactors.IsUniform(factors) ? [] : [.. original.Animations.Zip(scaled.Animations, static (first, second) => new WadScaledNumbers(GetBoxes(first), GetBoxes(second)))]
        };

    /// <summary>Moves, turns and scales the mesh of a static alone, as the static editor shows it, and remembers the scale. The boxes and the lights stay as they are.</summary>
    /// <param name="opened">The static before it was edited.</param>
    /// <param name="edited">The edited copy, which changes.</param>
    /// <param name="transform">The transform.</param>
    /// <remarks>Factors that differ and a turn that is not by quarters give a shape that no factors along the axes describe, so that forgets the original size.</remarks>
    public static void Transform(WadStatic opened, WadStatic edited, MeshTransform transform)
    {
        if (transform.IsNone)
            return;

        var note = edited.ScaleNote;
        bool hasChangedParts = ScaleFingerprint.HasChangedParts(edited);
        var factors = ScaleFactors.Combine(note?.Factors ?? Vector3.One, transform.Scale);
        bool isOnlyScaled = transform with { Scale = Vector3.One } is { IsNone: true };
        var originalMesh = note is null ? edited.Mesh : GetOriginal(edited.Mesh, note, 0);

        if (isOnlyScaled)
            edited.Mesh = WadModelScaling.Scale(originalMesh, factors);
        else
            transform.Apply(edited.Mesh);

        if (Turn(factors, transform) is not { } turned || turned == Vector3.One)
        {
            edited.ScaleNote = null;
            return;
        }

        var before = WadObjectEdits.CopyStatic(opened);
        before.ScaleNote = note;

        edited.ScaleNote = new WadScaleNote
        {
            Factors = turned,
            HasChangedParts = hasChangedParts,
            Shape = ScaleFingerprint.Compute(edited),
            Meshes = isOnlyScaled ? [new(GetNumbers(originalMesh), GetNumbers(edited.Mesh))] : [],
            Boxes = [new(GetOriginalBoxes(before, edited, turned), GetBoxes(edited))]
        };
    }

    // The boxes and the lights that nobody edited are as large as before, so they come back as they were at the original size. The edited ones fit the new size.
    private static float[] GetOriginalBoxes(WadStatic before, WadStatic edited, Vector3 factors)
    {
        float[] beforeNumbers = GetBoxes(before);
        float[] beforeOriginals = GetBoxes(GetOriginal(before));
        float[] numbers = GetBoxes(edited);
        float[] originals = Restore(numbers, null, GetBoxFactors(edited, factors));

        for (int i = 0; i < StaticBoxesLength; i++)
        {
            if (numbers[i] == beforeNumbers[i])
                originals[i] = beforeOriginals[i];
        }

        for (int light = 0; light < edited.Lights.Count; light++)
        {
            int index = before.Lights.FindIndex(other => other.Position == edited.Lights[light].Position && other.Radius == edited.Lights[light].Radius);

            if (index >= 0)
                Array.Copy(beforeOriginals, StaticBoxesLength + (index * LightLength), originals, StaticBoxesLength + (light * LightLength), LightLength);
        }

        return originals;
    }

    // The factors along the axes that a turned mesh has.
    private static Vector3? Turn(Vector3 factors, MeshTransform transform)
    {
        if (ScaleFactors.IsUniform(factors))
            return factors;

        var turn = (transform with { Scale = Vector3.One, Position = Vector3.Zero }).Vertices;
        Vector3[] axes = [Vector3.Abs(new(turn.M11, turn.M12, turn.M13)), Vector3.Abs(new(turn.M21, turn.M22, turn.M23)), Vector3.Abs(new(turn.M31, turn.M32, turn.M33))];
        var turned = Vector3.Zero;

        for (int axis = 0; axis < 3; axis++)
        {
            var whole = Vector3.Round(axes[axis]);

            if (Vector3.Distance(whole, axes[axis]) > 0.0001f)
                return null;

            turned += whole * factors[axis];
        }

        return turned;
    }

    private static WadMesh GetOriginal(WadMesh mesh, WadScaleNote note, int index)
    {
        var original = WadModelScaling.Scale(mesh, Vector3.One / note.Factors);

        for (int i = 0; i < original.VertexPositions.Count; i++)
            original.VertexPositions[i] = ScaleFactors.RemoveRounding(original.VertexPositions[i]);

        for (int i = 0; i < original.VertexNormals.Count; i++)
            original.VertexNormals[i] = ScaleFactors.RemoveRounding(original.VertexNormals[i]);

        if (original.VertexPositions.Count > 0)
            original.BoundingBox = original.CalculateBoundingBox();

        float[] numbers = GetNumbers(original);
        float[] current = GetNumbers(mesh);
        var known = note.Meshes.ElementAtOrDefault(index);

        for (int i = 0; i < MeshLength; i++)
            numbers[i] = Find(known, i, current[i]) ?? numbers[i];

        original.BoundingBox = GetBox(numbers);
        original.BoundingSphere = new BoundingSphere(new(numbers[BoxLength], numbers[BoxLength + 1], numbers[BoxLength + 2]), numbers[BoxLength + 3]);

        return original;
    }

    // Going back is not refused, however large the original was.
    private static WadResizeLimits GetWayBack(Vector3 factors)
        => new(Vector3.One / factors, Vector3.One);

    private static float[] Restore(float[] current, WadScaledNumbers? known, float[] factors)
        => [.. current.Select((number, index) => Find(known, index, number) ?? RemoveRounding(number / factors[index]))];

    private static float? Find(WadScaledNumbers? known, int index, float current)
        => known is not null && index < known.Current.Length && known.Current[index] == current ? known.Original[index] : null;

    private static float RemoveRounding(float value)
        => ScaleFactors.RemoveRounding(new Vector3(value)).X;

    private static IEnumerable<WadMesh> GetMeshes(WadMoveable moveable)
        => moveable.Skin is { } skin ? moveable.Bones.Select(static bone => bone.Mesh).Append(skin) : moveable.Bones.Select(static bone => bone.Mesh);

    private static float[] GetNumbers(WadMesh mesh)
        => [.. GetNumbers(mesh.BoundingBox), mesh.BoundingSphere.Center.X, mesh.BoundingSphere.Center.Y, mesh.BoundingSphere.Center.Z, mesh.BoundingSphere.Radius];

    private static float[] GetNumbers(BoundingBox box)
        => [box.Minimum.X, box.Minimum.Y, box.Minimum.Z, box.Maximum.X, box.Maximum.Y, box.Maximum.Z];

    private static BoundingBox GetBox(ReadOnlySpan<float> numbers)
        => new(new Vector3(numbers), new Vector3(numbers[3..]));

    private static float[] GetBoxes(WadAnimation animation)
        => [.. animation.KeyFrames.SelectMany(static keyFrame => GetNumbers(keyFrame.BoundingBox))];

    private static float[] GetBoxes(WadStatic wadStatic)
        =>
        [
            .. GetNumbers(wadStatic.VisibilityBox),
            .. GetNumbers(wadStatic.CollisionBox),
            .. wadStatic.Lights.SelectMany(static light => new[] { light.Position.X, light.Position.Y, light.Position.Z, light.Radius })
        ];

    private static float[] GetBoxFactors(WadStatic wadStatic, Vector3 factors)
    {
        float[] axes = [factors.X, factors.Y, factors.Z];
        float[] light = [.. axes, ScaleFactors.GetMean(factors)];

        return [.. axes, .. axes, .. axes, .. axes, .. Enumerable.Repeat(light, wadStatic.Lights.Count).SelectMany(static factor => factor)];
    }

    private static void SetBoxes(WadStatic wadStatic, ReadOnlySpan<float> numbers)
    {
        wadStatic.VisibilityBox = GetBox(numbers);
        wadStatic.CollisionBox = GetBox(numbers[BoxLength..]);

        for (int i = 0; i < wadStatic.Lights.Count; i++)
        {
            var light = numbers.Slice(StaticBoxesLength + (i * LightLength), LightLength);

            wadStatic.Lights[i] = new WadLight(new Vector3(light), light[3], wadStatic.Lights[i].Intensity);
        }
    }
}
