#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Adds the corners of a room's own geometry to a compiler's vertex list, made by the compiler's <see cref="RoomGeometryRules{TVertex}"/>, so that the
/// corners the rules call equal share one vertex (see <see cref="VertexMerger{TVertex}"/>).
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal sealed class RoomVertexMerger<TVertex> where TVertex : notnull
{
    private readonly Room _room;
    private readonly RoomGeometryRules<TVertex> _rules;
    private readonly VertexMerger<TVertex> _merger;

    /// <summary>Creates a merger that appends to <paramref name="vertices"/>.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="vertices">The vertex list of the compiled room.</param>
    /// <param name="rules">The rules of the compiler.</param>
    public RoomVertexMerger(Room room, List<TVertex> vertices, RoomGeometryRules<TVertex> rules)
    {
        _room = room;
        _rules = rules;
        _merger = new VertexMerger<TVertex>(vertices, rules.Comparer);
    }

    /// <summary>Returns the index of the vertex of a room geometry point, adding the vertex if no equal one is in the list.</summary>
    /// <param name="geometryVertex">The index of the point in the room geometry, a corner of a <see cref="RoomGeometryFace"/>.</param>
    /// <param name="corner">The corner of the face that the point is, from 0 to 3.</param>
    public int GetOrAdd(int geometryVertex, int corner)
    {
        var geometry = _room.RoomGeometry;
        return _merger.GetOrAdd(_rules.CreateVertex(_room, geometry.VertexPositions[geometryVertex], geometry.VertexColors[geometryVertex], corner));
    }
}
