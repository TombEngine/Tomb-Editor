#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the vertices of the imported geometry of a room to the vertices of that room in the TombEngine level format, and keeps its shading as it is in the file: an edge is hard where
/// the normals of the file differ, and smooth where they are the same.
/// </summary>
/// <remarks>
/// The compiler makes the normals of a level itself: the normal of a vertex is the average of the faces that share it. Two corners therefore share a vertex only when their normals
/// in the file are the same. Corners with the same normal but another color need a vertex each, and <see cref="SmoothAcrossColors"/> averages the faces of all of them. A model
/// whose file has no normals says nothing about its edges: its corners are joined by their place and color alone.
/// </remarks>
internal sealed class TombEngineImportedGeometryVertices
{
    // The cosine of about one degree. Some programs write the normals of one smooth corner with small differences between its faces.
    private const float SameNormalCosine = 0.99985f;

    private readonly List<TombEngineVertex> _roomVertices;
    private readonly int _firstImportedVertex;

    // A room and its imported geometry can have tens of thousands of vertices.
    private readonly VertexPlaces<(Vector3 Position, Vector3 Color, bool DoubleSided)> _places = new();

    // The normal that the file gives each imported vertex, or null when the file has none.
    private readonly List<Vector3?> _fileNormals = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEngineImportedGeometryVertices"/> class.
    /// </summary>
    /// <param name="roomVertices">The vertices of the room, before any imported geometry is added.</param>
    public TombEngineImportedGeometryVertices(List<TombEngineVertex> roomVertices)
    {
        _roomVertices = roomVertices;
        _firstImportedVertex = roomVertices.Count;

        foreach (TombEngineVertex vertex in roomVertices)
            _places.Add(PlaceOf(vertex));
    }

    /// <summary>
    /// Gets a vertex of the room at the same place, or adds the new one. The importer splits a model by its materials, so the corners of its faces come with a vertex each; joining
    /// them closes the model again.
    /// </summary>
    /// <param name="vertex">The vertex, with its color and its normal.</param>
    /// <param name="hasFileNormal">Whether the normal comes from the file of the model.</param>
    /// <returns>The index of the vertex in the room.</returns>
    public int GetOrAdd(TombEngineVertex vertex, bool hasFileNormal)
    {
        Vector3? fileNormal = hasFileNormal ? vertex.Normal : null;

        for (int i = _places.GetFirst(PlaceOf(vertex)); i != VertexPlaces<(Vector3, Vector3, bool)>.None; i = _places.GetNext(i))
        {
            TombEngineVertex existing = _roomVertices[i];

            // The normals of the room's own vertices are not known yet, so an imported corner at the same place joins them whatever its own normal is. A position or color that is
            // not a number has a place too, but it is equal to no other.
            if (existing.Position == vertex.Position && existing.Color == vertex.Color
                && (i < _firstImportedVertex || AreAlike(_fileNormals[i - _firstImportedVertex], fileNormal)))
            {
                return i;
            }
        }

        return Add(vertex, fileNormal);
    }

    /// <summary>Adds a vertex that no other corner may share, for geometry with sharp edges.</summary>
    /// <param name="vertex">The vertex.</param>
    /// <returns>The index of the vertex in the room.</returns>
    public int Add(TombEngineVertex vertex)
        => Add(vertex, fileNormal: null);

    /// <summary>
    /// Lets the vertices of a geometry that differ only in their color take their normal from the faces of all of them, so a change of color does not show as an edge. To be called
    /// once the faces of the geometry are added to its vertices.
    /// </summary>
    /// <param name="firstVertex">The first vertex that the geometry added to the room.</param>
    /// <param name="smoothedFaces">Receives the faces that the normal of such a vertex is averaged over.</param>
    public void SmoothAcrossColors(int firstVertex, Dictionary<TombEngineVertex, List<NormalHelper>> smoothedFaces)
    {
        var verticesByPlace = new Dictionary<Vector3, List<(TombEngineVertex Vertex, Vector3 Normal)>>();

        for (int i = firstVertex; i < _roomVertices.Count; i++)
        {
            if (_fileNormals[i - _firstImportedVertex] is not { } normal)
                continue;

            TombEngineVertex vertex = _roomVertices[i];

            if (!verticesByPlace.TryGetValue(vertex.Position, out List<(TombEngineVertex Vertex, Vector3 Normal)>? vertices))
                verticesByPlace.Add(vertex.Position, vertices = []);

            TombEngineVertex? twin = vertices.Find(other => other.Vertex.DoubleSided == vertex.DoubleSided && AreAlike(other.Normal, normal)).Vertex;

            if (twin is not null)
            {
                if (!smoothedFaces.TryGetValue(twin, out List<NormalHelper>? faces))
                    smoothedFaces.Add(twin, faces = [.. twin.NormalHelpers]);

                faces.AddRange(vertex.NormalHelpers);
                smoothedFaces.Add(vertex, faces);
            }

            vertices.Add((vertex, normal));
        }
    }

    private int Add(TombEngineVertex vertex, Vector3? fileNormal)
    {
        _roomVertices.Add(vertex);
        _fileNormals.Add(fileNormal);
        _places.Add(PlaceOf(vertex));

        return _roomVertices.Count - 1;
    }

    private static (Vector3 Position, Vector3 Color, bool DoubleSided) PlaceOf(TombEngineVertex vertex)
        => (vertex.Position, vertex.Color, vertex.DoubleSided);

    // A corner without a normal, or with one that is not a number because its face has no area, goes with every other.
    private static bool AreAlike(Vector3? first, Vector3? second)
    {
        if (first is not { } firstNormal || second is not { } secondNormal)
            return true;

        float cosine = Vector3.Dot(firstNormal, secondNormal);
        return float.IsNaN(cosine) || cosine >= SameNormalCosine;
    }
}
