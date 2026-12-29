using System.Collections.Generic;
using System.Numerics;

namespace TombLib.Extensions;

/// <summary>
/// What an object of a wad looks like.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Name">The name of the slot in the engine of the wad.</param>
public sealed record WadModel(WadSlot Slot, string Name)
{
    /// <summary>Gets the meshes: one for each bone of a moveable, the only one of a static mesh, and none of a sprite sequence.</summary>
    public IReadOnlyList<WadModelPart> Parts { get; init; } = [];

    /// <summary>Gets the mesh that covers all bones of a moveable at once, or <see langword="null"/> when it has none.</summary>
    public ExtensionMesh? Skin { get; init; }

    /// <summary>Gets the pictures of a sprite sequence.</summary>
    public IReadOnlyList<ExtensionPicture> Sprites { get; init; } = [];
}

/// <summary>
/// A mesh of an object of a wad.
/// </summary>
/// <param name="Mesh">The mesh, around the point that its bone turns about.</param>
/// <param name="Position">The place of that point in the object while no animation turns a bone.</param>
public sealed record WadModelPart(ExtensionMesh Mesh, Vector3 Position)
{
    /// <summary>Gets what brings the corners of the mesh to their places in the object as the editors show it: in the first frame of the animations. For a static mesh nothing moves.</summary>
    public Matrix4x4 Pose { get; init; } = Matrix4x4.Identity;

    /// <summary>Gets the name of the bone, or <see langword="null"/> for none.</summary>
    public string? Bone { get; init; }

    /// <summary>Gets the bone that this one hangs on, by its place in <see cref="WadModel.Parts"/>, or <see langword="null"/> for the first one.</summary>
    public int? Parent { get; init; }
}
