#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Wad.SkeletonEditing;

/// <summary>
/// The weights of a mesh after an edit of the list of the bones (<see cref="SkeletonEdits"/>). A weight names its bone by the index, so an edit that moves bones in the list gives it the new
/// index of the same bone.
/// </summary>
/// <remarks>
/// The mesh that comes in never changes, because other objects and undo steps can hold it: a mesh with other weights is a copy. A mesh without weights, or one that names none of the moved
/// bones, comes back itself. An index past the last bone, which no bone has, stays past it.
/// </remarks>
public static class BoneWeights
{
    /// <summary>Gets the mesh after a bone was added.</summary>
    /// <param name="mesh">The mesh, whose weights name the bones before the edit.</param>
    /// <param name="index">The index of the new bone.</param>
    /// <returns>The mesh with the weights after the edit.</returns>
    public static WadMesh Insert(WadMesh mesh, int index)
        => Renumber(mesh, bone => bone >= index ? bone + 1 : bone);

    /// <summary>Gets the mesh after a bone was removed. The vertices of the bone go to its parent, or to the new first bone when it had none.</summary>
    /// <param name="mesh">The mesh, whose weights name the bones before the edit.</param>
    /// <param name="index">The index that the bone had.</param>
    /// <param name="parent">The index of its parent, which is before it in the list (<see cref="SkeletonEdits.GetParents"/>), or <see langword="null"/>.</param>
    /// <returns>The mesh with the weights after the edit.</returns>
    public static WadMesh Remove(WadMesh mesh, int index, int? parent)
        => Renumber(mesh, bone => bone == index ? parent ?? 0 : bone > index ? bone - 1 : bone);

    /// <summary>Gets the mesh after two bones were swapped.</summary>
    /// <param name="mesh">The mesh, whose weights name the bones before the edit.</param>
    /// <param name="first">The index of one bone.</param>
    /// <param name="second">The index of the other bone.</param>
    /// <returns>The mesh with the weights after the edit.</returns>
    public static WadMesh Swap(WadMesh mesh, int first, int second)
        => Renumber(mesh, bone => bone == first ? second : bone == second ? first : bone);

    private static WadMesh Renumber(WadMesh mesh, Func<int, int> getNewIndex)
    {
        if (mesh.VertexWeights.Count == 0)
            return mesh;

        List<VertexWeight> weights = mesh.VertexWeights.ConvertAll(weight => Renumber(weight, getNewIndex));

        if (weights.SequenceEqual(mesh.VertexWeights))
            return mesh;

        WadMesh copy = mesh.Clone();
        copy.VertexWeights = weights;

        return copy;
    }

    private static VertexWeight Renumber(VertexWeight weight, Func<int, int> getNewIndex)
    {
        var result = new VertexWeight();

        for (int slot = 0; slot < weight.Index.Length; slot++)
        {
            int bone = getNewIndex(weight.Index[slot]);
            float strength = weight.Weight[slot];

            // The parent of a removed bone can move the vertex already: it gets both strengths in one slot.
            int same = strength == 0.0f ? -1 : Array.FindIndex(result.Index, 0, slot, other => other == bone);

            if (same >= 0 && result.Weight[same] != 0.0f)
            {
                result.Weight[same] += strength;
                continue;
            }

            result.Index[slot] = bone;
            result.Weight[slot] = strength;
        }

        return result;
    }
}
