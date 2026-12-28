#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.SkeletonEditor;

/// <summary>What the skeleton editor can change, at one time, which an undo step holds. The meshes are shared with the editor, and a deleted bone keeps its rotations itself.</summary>
/// <param name="bones">The bones in their order.</param>
/// <param name="skin">The skin of the moveable, or <see langword="null"/>.</param>
/// <param name="selected">The selected bone, or <see langword="null"/>.</param>
internal sealed class SkeletonState(IReadOnlyList<SkeletonState.Bone> bones, WadMesh? skin, WadMeshBoneNode? selected) : IEquatable<SkeletonState>
{
    /// <summary>Gets the bones in their order.</summary>
    public IReadOnlyList<Bone> Bones { get; } = bones;

    /// <summary>Gets the skin of the moveable, or <see langword="null"/>.</summary>
    public WadMesh? Skin { get; } = skin;

    /// <summary>Gets the selected bone, or <see langword="null"/>. It does not count when two states are compared.</summary>
    public WadMeshBoneNode? Selected { get; } = selected;

    /// <inheritdoc/>
    public bool Equals(SkeletonState? other)
        => other is not null && Skin == other.Skin && Bones.SequenceEqual(other.Bones);

    /// <summary>Tells whether another state would be saved the same. Unlike <see cref="Equals(SkeletonState)"/>, which undo steps need, it takes two meshes with equal content for one.</summary>
    /// <param name="other">The other state.</param>
    /// <returns><see langword="true"/> when nothing differs.</returns>
    public bool HasSameContent(SkeletonState other)
        => IsSameMesh(Skin, other.Skin) && Bones.Count == other.Bones.Count
            && Bones.Zip(other.Bones).All(static pair => pair.First with { Mesh = pair.Second.Mesh } == pair.Second && IsSameMesh(pair.First.Mesh, pair.Second.Mesh));

    // The content is read only for two objects, which keeps the usual case quick.
    private static bool IsSameMesh(WadMesh? first, WadMesh? second)
        => first == second || (first is not null && second is not null && first.HasSameContent(second));

    /// <inheritdoc/>
    public override bool Equals(object? obj)
        => Equals(obj as SkeletonState);

    /// <inheritdoc/>
    public override int GetHashCode()
        => Bones.Count;

    /// <summary>One bone.</summary>
    /// <param name="Node">The bone in the view, whose values the other parameters hold.</param>
    /// <param name="Name">The name.</param>
    /// <param name="Link">The link to the bones before it.</param>
    /// <param name="Offset">The offset to its parent.</param>
    /// <param name="Mesh">The mesh.</param>
    /// <param name="SkinMesh">The mesh of the skin that stands in for a dummy mesh, or <see langword="null"/>.</param>
    /// <param name="LightingType">The lighting of the mesh.</param>
    /// <param name="Hidden">Whether the mesh is hidden.</param>
    internal readonly record struct Bone(WadMeshBoneNode Node, string Name, WadLinkOpcode Link, Vector3 Offset, WadMesh Mesh, WadMesh? SkinMesh, WadMeshLightingType LightingType, bool Hidden)
    {
        /// <summary>Takes the values that a bone has now.</summary>
        /// <param name="node">The bone.</param>
        /// <returns>The values.</returns>
        public static Bone Of(WadMeshBoneNode node)
            => new(node, node.Bone.Name, node.Bone.OpCode, node.Bone.Translation, node.Bone.Mesh, node.SkinMesh, node.Bone.Mesh.LightingType, node.Bone.Mesh.Hidden);

        /// <summary>Gives the bone the values back.</summary>
        public void Restore()
        {
            Node.Bone.Name = Name;
            Node.Bone.OpCode = Link;
            Node.Bone.Translation = Offset;
            Node.SetMeshes(Mesh, SkinMesh);
            Mesh.LightingType = LightingType;
            Mesh.Hidden = Hidden;
        }
    }
}
