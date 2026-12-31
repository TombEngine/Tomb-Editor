#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.StaticEditor;

/// <summary>What the static editor can change, at one time, which an undo step holds. The mesh is shared with the editor; its normals and colours, which the editor rewrites, are copies.</summary>
internal sealed record StaticState
{
    /// <summary>Gets the visibility box, and whether its values were typed, which alone is no difference.</summary>
    public required (BoundingBox Box, bool IsEdited) VisibilityBox { get; init; }

    /// <summary>Gets the collision box, and whether its values were typed, which alone is no difference.</summary>
    public required (BoundingBox Box, bool IsEdited) CollisionBox { get; init; }

    /// <summary>Gets the ambient light.</summary>
    public required short AmbientLight { get; init; }

    /// <summary>Gets whether the static shatters.</summary>
    public required bool Shatter { get; init; }

    /// <summary>Gets the sound of the shattering.</summary>
    public required int ShatterSoundId { get; init; }

    /// <summary>Gets the mesh.</summary>
    public required WadMesh Mesh { get; init; }

    /// <summary>Gets what the static remembers of its resizes before the scale of <see cref="Transform"/>, or <see langword="null"/>. It changes only together with the mesh.</summary>
    public required WadScaleNote? ScaleNote { get; init; }

    /// <summary>Gets the lighting of the mesh.</summary>
    public required WadMeshLightingType LightingType { get; init; }

    /// <summary>Gets the position, the rotation and the scale that the mesh gets when the editor is accepted.</summary>
    public required (Vector3 Position, Vector3 Rotation, Vector3 Scale) Transform { get; init; }

    /// <summary>Gets the lights with their values.</summary>
    public required IReadOnlyList<(WadLight Light, Vector3 Position, float Radius, float Intensity)> Lights { get; init; }

    /// <summary>Gets the normals of the mesh.</summary>
    public required Vector3[] Normals { get; init; }

    /// <summary>Gets the vertex colours of the mesh.</summary>
    public required Vector3[] Colors { get; init; }

    /// <summary>Gets the selected light, or <see langword="null"/>. It does not count when two states are compared.</summary>
    public WadLight? SelectedLight { get; init; }

    /// <summary>Copies the values of a list, or gives the copy again that was made before when nothing changed since.</summary>
    /// <param name="values">The values.</param>
    /// <param name="last">The last copy, or <see langword="null"/>.</param>
    /// <returns>The copy.</returns>
    public static Vector3[] Copy(IReadOnlyList<Vector3> values, Vector3[]? last)
        => last is not null && last.SequenceEqual(values) ? last : [.. values];

    /// <inheritdoc/>
    public bool Equals(StaticState? other)
        => other is not null
            && VisibilityBox.Box == other.VisibilityBox.Box && CollisionBox.Box == other.CollisionBox.Box
            && AmbientLight == other.AmbientLight && Shatter == other.Shatter && ShatterSoundId == other.ShatterSoundId
            && ReferenceEquals(Mesh, other.Mesh) && LightingType == other.LightingType && Transform.Equals(other.Transform)
            && Lights.SequenceEqual(other.Lights) && IsSame(Normals, other.Normals) && IsSame(Colors, other.Colors);

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(Transform, AmbientLight, Lights.Count);

    private static bool IsSame(Vector3[] first, Vector3[] second)
        => ReferenceEquals(first, second) || first.AsSpan().SequenceEqual(second);
}
