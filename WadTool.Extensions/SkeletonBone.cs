using System.Numerics;

namespace WadTool.Extensions;

/// <summary>
/// A bone of a moveable. The order of the bones and their links make the tree.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Offset">Where the point that the bone turns about is, from the one of its parent. WadTool cuts a new offset to whole numbers from -32768 to 32767.</param>
public sealed record SkeletonBone(string Name, Vector3 Offset)
{
    /// <summary>Gets how the bone finds its parent. The first bone has none, so its link says nothing.</summary>
    public BoneLink Link { get; init; }

    /// <summary>
    /// Gets which bone this was before the edit, by its place in the list then, or <see langword="null"/> for a new bone. The key frames, the mesh and the weights of the meshes follow it to its new place.
    /// A skeleton that was read has the place of each bone here.
    /// </summary>
    public int? Origin { get; init; }

    /// <summary>
    /// Gets the new mesh of the bone, which <see cref="IWadModels"/> has read or made for a wad of the same engine. Without it, the bone keeps its mesh; a new bone needs one. The weights of the new mesh name
    /// the bones by their places after the edit.
    /// </summary>
    /// <remarks>It is always <see langword="null"/> in a skeleton that was read. <see cref="TombLib.Extensions.WadModel"/> has the meshes.</remarks>
    public IWadMesh? Mesh { get; init; }
}

/// <summary>
/// How a bone finds its parent. The games go through the list and can remember places in it.
/// </summary>
public enum BoneLink
{
    /// <summary>
    /// The bone hangs on the one before it in the list.
    /// </summary>
    Previous,

    /// <summary>
    /// The bone hangs on the one that was remembered last, which is forgotten then ("pop").
    /// </summary>
    Pop,

    /// <summary>
    /// The bone hangs on the one before it, which is remembered ("push").
    /// </summary>
    Push,

    /// <summary>
    /// The bone hangs on the one that was remembered last, which stays remembered.
    /// </summary>
    Read
}
