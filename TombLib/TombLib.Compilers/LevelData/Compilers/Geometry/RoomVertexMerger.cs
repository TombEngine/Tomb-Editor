#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the corners of the faces of a room to a compiler's vertex list, made by the compiler's <see cref="RoomGeometryRules{TVertex}"/>, so that the
/// corners the rules call equal share one vertex (see <see cref="VertexMerger{TVertex}"/>).
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed class RoomVertexMerger<TVertex> where TVertex : notnull
{
    private readonly Room _room;
    private readonly RoomFaces _faces;
    private readonly IReadOnlyList<Vector3> _colors;
    private readonly RoomGeometryRules<TVertex> _rules;
    private readonly VertexMerger<TVertex> _merger;

    /// <summary>Creates a merger that appends to <paramref name="vertices"/>.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="vertices">The vertex list of the compiled room.</param>
    /// <param name="rules">The rules of the compiler.</param>
    /// <param name="colors">The light of each vertex of the faces of the room, or <see langword="null"/> for the one that they hold.</param>
    public RoomVertexMerger(Room room, List<TVertex> vertices, RoomGeometryRules<TVertex> rules, IReadOnlyList<Vector3>? colors = null)
    {
        _room = room;
        _faces = room.Drawn;
        _colors = colors ?? _faces.Colors;
        _rules = rules;
        _merger = new VertexMerger<TVertex>(vertices, rules.Comparer);
    }

    /// <summary>Adds the corners of a face in their order, except those that are equal to a vertex in the list.</summary>
    /// <param name="face">The face.</param>
    /// <returns>The index of the vertex of each corner.</returns>
    public int[] GetOrAdd(in RoomFace face)
    {
        var vertices = new int[_faces.CornerCount(face)];

        for (int number = 0; number < vertices.Length; number++)
            vertices[number] = GetOrAdd(_faces.Corner(face, number), number);

        return vertices;
    }

    /// <summary>Returns the index of the vertex of a corner, adding the vertex if no equal one is in the list.</summary>
    /// <param name="roomVertex">The index of the vertex in the faces of the room.</param>
    /// <param name="corner">The corner of the face that the vertex is, from 0 to 3.</param>
    public int GetOrAdd(int roomVertex, int corner)
        => GetOrAdd(_rules.CreateVertex(_room, _faces.Positions[roomVertex], _colors[roomVertex], corner));

    /// <summary>Returns the index of a vertex, adding it if no equal one is in the list.</summary>
    /// <param name="vertex">The vertex, made by the rules of the compiler.</param>
    public int GetOrAdd(TVertex vertex)
        => _merger.GetOrAdd(vertex);

    /// <inheritdoc cref="VertexMerger{TVertex}.TryGet"/>
    public bool TryGet(TVertex vertex, out int index)
        => _merger.TryGet(vertex, out index);
}
