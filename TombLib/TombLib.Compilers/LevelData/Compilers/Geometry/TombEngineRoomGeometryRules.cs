#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The room geometry rules of the TombEngine compiler: vertices in world units with Y down, the light as a color at half its value, the corner of the
/// face that added the vertex kept with it, and textures of up to 1024 pixels on a face.
/// </summary>
internal sealed class TombEngineRoomGeometryRules : RoomGeometryRules<TombEngineVertex>
{
    private TombEngineRoomGeometryRules() { }

    /// <summary>Gets the rules instance.</summary>
    public static TombEngineRoomGeometryRules Instance { get; } = new();

    public override IEqualityComparer<TombEngineVertex> Comparer => TombEngineRoomVertexComparer.Instance;

    public override float MaxTexCoordSpan => 1024.0f;

    public override TombEngineVertex CreateVertex(Room room, Vector3 position, Vector3 color, int corner)
    {
        var trVertex = new TombEngineVertex();

        trVertex.Position = new Vector3(position.X, -(position.Y + room.WorldPos.Y), position.Z);
        trVertex.Color = LevelCompilerTombEngine.NormalizeColorRange(color);
        trVertex.IsOnPortal = false;
        trVertex.IndexInPoly = corner;

        return trVertex;
    }
}
