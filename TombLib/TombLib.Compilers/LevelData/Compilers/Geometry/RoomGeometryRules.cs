#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The points where the compilers turn a room's own geometry into vertices differently: the vertex type with its colors, and which vertices
/// count as one. <see cref="RoomGeometryFaces"/> and <see cref="RoomVertexMerger{TVertex}"/> hold what they share.
/// </summary>
/// <typeparam name="TVertex">The room vertex type of the compiler.</typeparam>
internal abstract class RoomGeometryRules<TVertex> where TVertex : notnull
{
    private protected RoomGeometryRules() { }

    /// <summary>Gets the comparer that decides which vertices the compiler writes as one.</summary>
    public abstract IEqualityComparer<TVertex> Comparer { get; }

    /// <summary>Makes the vertex the compiler writes for a corner of a face.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position in the room, in world units with Y up, as <see cref="RoomFaces.Positions"/> holds it.</param>
    /// <param name="color">The light of the corner, as <see cref="RoomFaces.Colors"/> holds it.</param>
    /// <param name="corner">The corner of the face that adds the vertex, from 0 to 3.</param>
    public abstract TVertex CreateVertex(Room room, Vector3 position, Vector3 color, int corner);

    /// <summary>Tells whether the level file has a number for a position. A room of the editor always fits, but a face that an extension added can reach out of it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position in the room, in world units with Y up.</param>
    public virtual bool HasPlace(Room room, Vector3 position)
        => true;
}
