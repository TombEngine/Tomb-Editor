#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The points where the compilers turn a room's own geometry into vertices differently: the vertex type with its colors, which vertices count as one,
/// and how large a texture may be on one face. <see cref="RoomGeometryFaces"/> and <see cref="RoomVertexMerger{TVertex}"/> hold what they share.
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal abstract class RoomGeometryRules<TVertex> where TVertex : notnull
{
    private protected RoomGeometryRules() { }

    /// <summary>Gets the comparer that decides which vertices the compiler writes as one.</summary>
    public abstract IEqualityComparer<TVertex> Comparer { get; }

    /// <summary>Gets the largest span of texture coordinates the engine draws on one face, in pixels.</summary>
    public abstract float MaxTexCoordSpan { get; }

    /// <summary>Makes the vertex the compiler writes for a point of the room geometry.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position in the room, in world units with Y up, as <see cref="RoomGeometry.VertexPositions"/> holds it.</param>
    /// <param name="color">The light of the point, as <see cref="RoomGeometry.VertexColors"/> holds it.</param>
    /// <param name="corner">The corner of the face that adds the vertex, from 0 to 3.</param>
    public abstract TVertex CreateVertex(Room room, Vector3 position, Vector3 color, int corner);
}
