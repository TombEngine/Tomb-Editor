#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.Wad.MeshEditing;

/// <summary>
/// The edits of the per-vertex data of a mesh that the mesh editor makes: the order of the vertices (remap and automatic fit), the vertex effects, the vertex shades and the
/// vertex weights. Each edit changes the mesh in place; the caller records the undo step first.
/// </summary>
public static class MeshVertexEdits
{
    /// <summary>
    /// Swaps the positions of two vertices and makes every face that used one of them use the other, so the mesh looks the same with its vertices in another order. Only the
    /// positions move; the normals, shades, effects and weights stay at their indices.
    /// </summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="oldIndex">The index of the vertex that moves.</param>
    /// <param name="newIndex">The index that it moves to.</param>
    /// <returns>The number of faces that changed, or zero when either index is past the last vertex.</returns>
    public static int Remap(WadMesh mesh, int oldIndex, int newIndex)
    {
        if (oldIndex >= mesh.VertexPositions.Count || newIndex >= mesh.VertexPositions.Count)
            return 0;

        var count = 0;
        (mesh.VertexPositions[newIndex], mesh.VertexPositions[oldIndex]) = (mesh.VertexPositions[oldIndex], mesh.VertexPositions[newIndex]);

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            var poly = mesh.Polys[i];
            bool changed = Swap(ref poly.Index0, oldIndex, newIndex);
            changed |= Swap(ref poly.Index1, oldIndex, newIndex);
            changed |= Swap(ref poly.Index2, oldIndex, newIndex);

            if (poly.Shape == WadPolygonShape.Quad)
                changed |= Swap(ref poly.Index3, oldIndex, newIndex);

            if (!changed)
                continue;

            mesh.Polys[i] = poly;
            count++;
        }

        return count;
    }

    /// <summary>
    /// Moves the vertices of the open edges of a mesh (the edges that only one face has) that lie past the safe remap limit to the lowest free indices, so that the vertices that
    /// a game can join to another mesh fit under the limit.
    /// </summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="safeLimit">The highest vertex index that the game joins safely.</param>
    /// <returns>The next index that the fit would have used: zero when nothing was moved.</returns>
    public static int AutoFit(WadMesh mesh, int safeLimit)
    {
        var edges = new List<FaceEdge>();

        foreach (var poly in mesh.Polys)
        {
            edges.Add(new FaceEdge(poly.Index0, poly.Index1));
            edges.Add(new FaceEdge(poly.Index1, poly.Index2));

            if (poly.IsTriangle)
            {
                edges.Add(new FaceEdge(poly.Index2, poly.Index0));
            }
            else
            {
                edges.Add(new FaceEdge(poly.Index2, poly.Index3));
                edges.Add(new FaceEdge(poly.Index3, poly.Index0));
            }
        }

        var orphans = edges.GroupBy(edge => edge).Where(group => group.Count() == 1).Select(group => group.Key).ToList();
        var remapped = new List<int>();
        var count = 0;

        foreach (var orphan in orphans)
        {
            foreach (var point in orphan.Points)
            {
                if (remapped.Contains(point) || point <= safeLimit)
                    continue;

                while (orphans.Any(edge => edge.Points[0] == count || edge.Points[1] == count))
                {
                    count++;

                    if (count > safeLimit || count == mesh.VertexPositions.Count - 1)
                        return count;
                }

                Remap(mesh, point, count);
                remapped.Add(point);
                count++;
            }
        }

        return count;
    }

    /// <summary>Gives every vertex of a mesh the same effects. The mesh has its effects (<see cref="WadMesh.HasAttributes"/>).</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="attributes">The effects.</param>
    public static void SetAllAttributes(WadMesh mesh, VertexAttributes attributes)
    {
        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexAttributes[i] = attributes;
    }

    /// <summary>Gives every vertex of a mesh the same shade. The mesh has its shades (<see cref="WadMesh.HasColors"/>).</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="color">The shade, in the range of the vertex colors of a mesh.</param>
    public static void SetAllColors(WadMesh mesh, Vector3 color)
    {
        for (int i = 0; i < mesh.VertexPositions.Count; i++)
            mesh.VertexColors[i] = color;
    }

    /// <summary>Gives one vertex of a mesh the bones and weights of <paramref name="weight"/>. Each vertex gets a weight of its own, so a later edit of one leaves the others.</summary>
    /// <param name="mesh">The mesh, which has its weights (<see cref="WadMesh.HasWeights"/>).</param>
    /// <param name="index">The index of the vertex.</param>
    /// <param name="weight">The bones and weights of the four slots.</param>
    public static void SetWeight(WadMesh mesh, int index, MeshVertexWeight weight)
        => mesh.VertexWeights[index] = weight.ToVertexWeight();

    /// <summary>Gives every vertex of a mesh the bones and weights of <paramref name="weight"/>, each vertex a weight of its own.</summary>
    /// <param name="mesh">The mesh, which has its weights (<see cref="WadMesh.HasWeights"/>).</param>
    /// <param name="weight">The bones and weights of the four slots.</param>
    public static void SetAllWeights(WadMesh mesh, MeshVertexWeight weight)
    {
        for (int i = 0; i < mesh.VertexWeights.Count; i++)
            SetWeight(mesh, i, weight);
    }

    /// <summary>
    /// Turns the shades of the legacy engines into vertex effects: a dark vertex moves (below half brightness), a bright one glows (from half to full), and the shades are
    /// dropped. A mesh without shades gets effects that do nothing.
    /// </summary>
    /// <param name="mesh">The mesh.</param>
    public static void ConvertShadesToEffects(WadMesh mesh)
    {
        mesh.VertexAttributes.Clear();

        if (!mesh.HasColors)
        {
            mesh.VertexAttributes = Enumerable.Repeat(new VertexAttributes(), mesh.VertexPositions.Count).ToList();
            return;
        }

        for (int i = 0; i < mesh.VertexColors.Count; i++)
        {
            var attributes = new VertexAttributes();
            var luma = mesh.VertexColors[i].GetLuma();

            if (luma < 0.5f)
                attributes.Move = (int)(luma * 2.0f * 63.0f);
            else if (luma < 1.0f)
                attributes.Glow = (int)((luma - 0.5f) * 63.0f);

            mesh.VertexAttributes.Add(attributes);
        }

        mesh.VertexColors.Clear();
    }

    private static bool Swap(ref int index, int oldIndex, int newIndex)
    {
        if (index == oldIndex)
        {
            index = newIndex;
            return true;
        }

        if (index == newIndex)
        {
            index = oldIndex;
            return true;
        }

        return false;
    }

    // An edge of a face, equal to the same edge of another face whichever way that face runs.
    private sealed class FaceEdge : IEquatable<FaceEdge>
    {
        public FaceEdge(int first, int second)
            => Points = [first, second];

        public int[] Points { get; }

        public bool Equals(FaceEdge? other)
            => other is not null && ((other.Points[0] == Points[0] && other.Points[1] == Points[1]) || (other.Points[1] == Points[0] && other.Points[0] == Points[1]));

        public override bool Equals(object? obj)
            => Equals(obj as FaceEdge);

        public override int GetHashCode()
            => Points[0].GetHashCode() ^ Points[1].GetHashCode();
    }
}
