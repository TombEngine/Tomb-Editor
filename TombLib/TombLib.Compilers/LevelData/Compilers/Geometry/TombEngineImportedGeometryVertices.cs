#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the vertices of one imported geometry to the vertices of its room in the TombEngine level format, and keeps its shading as it is in the file: an edge is hard where the normals
/// of the file differ, and smooth where they are the same.
/// </summary>
/// <remarks>
/// The compiler makes the normals of a level itself: the normal of a vertex is the average of the faces that share it. Two corners therefore share a vertex only when their normals
/// in the file are the same. Corners with the same normal but another color need a vertex each, and <see cref="SmoothAcrossColors"/> averages the faces of all of them.
/// </remarks>
internal sealed class TombEngineImportedGeometryVertices
{
    // The cosine of about one degree. Some programs write the normals of one smooth corner with small differences between its faces.
    private const float SameNormalCosine = 0.99985f;

    private readonly List<TombEngineVertex> _roomVertices;
    private readonly bool _sharpEdges;
    private readonly int _firstImportedVertex;
    private readonly int _firstOwnVertex;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEngineImportedGeometryVertices"/> class.
    /// </summary>
    /// <param name="geometry">The imported geometry.</param>
    /// <param name="roomVertices">The vertices of the room.</param>
    /// <param name="firstImportedVertex">The number of vertices that the room had before its first imported geometry.</param>
    public TombEngineImportedGeometryVertices(ImportedGeometryInstance geometry, List<TombEngineVertex> roomVertices, int firstImportedVertex)
    {
        _roomVertices = roomVertices;
        _sharpEdges = geometry.SharpEdges;
        _firstImportedVertex = firstImportedVertex;
        _firstOwnVertex = roomVertices.Count;
    }

    /// <summary>
    /// Gets a vertex of the room at the same place, or adds the new one. The importer splits a model by its materials, so the corners of its faces come with a vertex each; joining
    /// them closes the model again. The corners of a geometry with sharp edges stay apart.
    /// </summary>
    /// <param name="vertex">The vertex, with its color and its normal from the file.</param>
    /// <returns>The index of the vertex in the room.</returns>
    public int GetOrAdd(TombEngineVertex vertex)
    {
        if (!_sharpEdges)
        {
            for (int i = 0; i < _roomVertices.Count; i++)
            {
                TombEngineVertex existing = _roomVertices[i];

                // The normals of the room's own vertices are not known yet, so an imported corner at the same place joins them whatever its own normal is.
                if (existing.Position == vertex.Position && existing.Color == vertex.Color && existing.DoubleSided == vertex.DoubleSided
                    && (i < _firstImportedVertex || HasSameNormal(existing, vertex)))
                {
                    return i;
                }
            }
        }

        _roomVertices.Add(vertex);
        return _roomVertices.Count - 1;
    }

    /// <summary>
    /// Lets the vertices of the geometry that differ only in their color take their normal from the faces of all of them, so a change of color does not show as an edge. To be called
    /// once the faces of the geometry are added to its vertices.
    /// </summary>
    public void SmoothAcrossColors()
    {
        if (_sharpEdges)
            return;

        var verticesByPlace = new Dictionary<Vector3, List<TombEngineVertex>>();

        for (int i = _firstOwnVertex; i < _roomVertices.Count; i++)
        {
            TombEngineVertex vertex = _roomVertices[i];

            if (!verticesByPlace.TryGetValue(vertex.Position, out List<TombEngineVertex>? vertices))
                verticesByPlace.Add(vertex.Position, vertices = []);

            TombEngineVertex? twin = vertices.Find(other => other.DoubleSided == vertex.DoubleSided && HasSameNormal(other, vertex));

            if (twin is not null)
            {
                twin.SmoothedFaces ??= [.. twin.NormalHelpers];
                twin.SmoothedFaces.AddRange(vertex.NormalHelpers);
                vertex.SmoothedFaces = twin.SmoothedFaces;
            }

            vertices.Add(vertex);
        }
    }

    // A face without an area has no normal: such corners are joined by their place and color alone.
    private static bool HasSameNormal(TombEngineVertex first, TombEngineVertex second)
    {
        float cosine = Vector3.Dot(first.Normal, second.Normal);
        return float.IsNaN(cosine) || cosine >= SameNormalCosine;
    }
}
