#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.Lighting;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the corners of the faces that extensions added to a room to a compiler's vertex list. A corner that is the same as one of the faces of the sectors shares its vertex. The others share one
/// only among each other, and only when the light of the rooms behind the portals changes them in the same way (<see cref="AddedVertexLight{TVertex}"/>).
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed class AddedVertexMerger<TVertex> where TVertex : notnull
{
    private readonly Room _room;
    private readonly List<TVertex> _vertices;
    private readonly RoomGeometryRules<TVertex> _rules;
    private readonly RoomVertexMerger<TVertex> _plainMerger;

    // Each different vertex has a number here, also the ends of the edges.
    private readonly Dictionary<TVertex, int> _numbers;
    private readonly List<TVertex> _numbered = [];

    // The indices of the added vertices in the list of the room.
    private readonly Dictionary<(int Number, EdgeKey? Edge), int> _indices = [];

    /// <summary>Creates a merger that appends to <paramref name="vertices"/>.</summary>
    /// <param name="room">The room, with its geometry built and lit.</param>
    /// <param name="vertices">The vertex list of the compiled room.</param>
    /// <param name="rules">The rules of the compiler.</param>
    /// <param name="plainMerger">What adds the faces of the sectors to the same list.</param>
    public AddedVertexMerger(Room room, List<TVertex> vertices, RoomGeometryRules<TVertex> rules, RoomVertexMerger<TVertex> plainMerger)
    {
        _room = room;
        _vertices = vertices;
        _rules = rules;
        _plainMerger = plainMerger;
        _numbers = new Dictionary<TVertex, int>(rules.Comparer);
    }

    /// <summary>Makes the vertices of a face. Afterwards the room is not needed for them any more.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The vertex of each corner.</returns>
    public AddedVertex<TVertex>[] CreateVertices(in WrittenAddedFace face)
    {
        var vertices = new AddedVertex<TVertex>[face.CornerCount];

        for (int number = 0; number < vertices.Length; number++)
            vertices[number] = CreateVertex(face, number);

        return vertices;
    }

    /// <summary>Adds vertices, except those that can share one in the list.</summary>
    /// <param name="vertices">The vertices from <see cref="CreateVertices"/>.</param>
    /// <returns>The index of each vertex.</returns>
    public int[] GetOrAdd(AddedVertex<TVertex>[] vertices)
        => Array.ConvertAll(vertices, GetOrAdd);

    /// <summary>Gets what the matching of the light at the portals has to know about the vertices. The list of the room must be complete.</summary>
    /// <returns>The light, or <see langword="null"/> when all vertices are those of the faces of the sectors.</returns>
    public AddedVertexLight<TVertex>? CreateLight()
    {
        if (_indices.Count == 0)
            return null;

        var edgeVertices = new List<EdgeVertex>();
        var missingEnds = new List<TVertex>();
        var endIndices = new Dictionary<int, int>();

        foreach (((_, EdgeKey? key), int index) in _indices)
        {
            if (key is { } edge)
                edgeVertices.Add(new EdgeVertex(index, IndexOfEnd(edge.First), edge.FirstShare, IndexOfEnd(edge.Second), edge.SecondShare, edge.OwnColor));
        }

        return new AddedVertexLight<TVertex>(new HashSet<int>(_indices.Values), edgeVertices, missingEnds);

        int IndexOfEnd(int number)
        {
            if (endIndices.TryGetValue(number, out int index))
                return index;

            if (!_plainMerger.TryGet(_numbered[number], out index))
            {
                index = _vertices.Count + missingEnds.Count;
                missingEnds.Add(_numbered[number]);
            }

            endIndices.Add(number, index);
            return index;
        }
    }

    private AddedVertex<TVertex> CreateVertex(in WrittenAddedFace face, int number)
    {
        AddedRoomCorner corner = face.CornerOf(number);
        TVertex vertex = _rules.CreateVertex(_room, corner.Position, face.ColorOf(number), number);

        if (!corner.IsOnBorder || !face.Face.Group.IsLitByRoom)
            return new AddedVertex<TVertex>(vertex, IsPlain: false, Edge: null);

        // On an edge the share of the vertex across from it is nothing.
        Vector3 weights = corner.Place.Weights;
        int across = weights.X == 0.0f ? 0 : weights.Y == 0.0f ? 1 : 2;
        int first = (across + 1) % 3;
        int second = (across + 2) % 3;

        if (corner.OwnColor == Vector3.One && (weights[first] == 0.0f || weights[second] == 0.0f))
            return new AddedVertex<TVertex>(vertex, IsPlain: true, Edge: null);

        return new AddedVertex<TVertex>(vertex, IsPlain: false,
            new AddedVertexEdge<TVertex>(CreateEnd(corner.Place.FirstVertex + first), weights[first], CreateEnd(corner.Place.FirstVertex + second), weights[second], corner.OwnColor));
    }

    private TVertex CreateEnd(int plainVertex)
        => _rules.CreateVertex(_room, _room.Plain.Positions[plainVertex], _room.Plain.Colors[plainVertex], corner: 0);

    private int GetOrAdd(AddedVertex<TVertex> added)
    {
        if (added.IsPlain)
            return _plainMerger.GetOrAdd(added.Vertex);

        EdgeKey? edge = added.Edge is null ? null : KeyOf(added.Edge);
        (int, EdgeKey?) key = (NumberOf(added.Vertex), edge);

        if (_indices.TryGetValue(key, out int index))
            return index;

        index = _vertices.Count;
        _vertices.Add(added.Vertex);
        _indices.Add(key, index);

        return index;
    }

    // The sector on the other side of an edge has its ends in another order.
    private EdgeKey KeyOf(AddedVertexEdge<TVertex> edge)
    {
        int first = NumberOf(edge.First);
        int second = NumberOf(edge.Second);

        return first <= second
            ? new EdgeKey(first, edge.FirstShare, second, edge.SecondShare, edge.OwnColor)
            : new EdgeKey(second, edge.SecondShare, first, edge.FirstShare, edge.OwnColor);
    }

    private int NumberOf(TVertex vertex)
    {
        if (_numbers.TryGetValue(vertex, out int number))
            return number;

        number = _numbered.Count;
        _numbered.Add(vertex);
        _numbers.Add(vertex, number);

        return number;
    }

    private readonly record struct EdgeKey(int First, float FirstShare, int Second, float SecondShare, Vector3 OwnColor);
}
