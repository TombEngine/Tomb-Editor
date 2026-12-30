#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The room geometry rules of the classic compiler: vertices in whole world units with Y down, and the light packed by game version (a 32-bit color
/// for TR5, two 16-bit words otherwise).
/// </summary>
internal sealed class ClassicRoomGeometryRules : RoomGeometryRules<tr_room_vertex>
{
    private ClassicRoomGeometryRules() { }

    /// <summary>Gets the rules instance.</summary>
    public static ClassicRoomGeometryRules Instance { get; } = new();

    public override IEqualityComparer<tr_room_vertex> Comparer => ClassicRoomVertexComparer.Instance;

    /// <remarks>The corner is not kept: the classic vertex has no field for it.</remarks>
    public override tr_room_vertex CreateVertex(Room room, Vector3 position, Vector3 color, int corner)
    {
        tr_room_vertex trVertex;
        trVertex.Position = new tr_vertex
        {
            X = (short)position.X,
            Y = (short)-(position.Y + room.WorldPos.Y),
            Z = (short)position.Z
        };

        trVertex.Lighting1 = 0;
        trVertex.Attributes = 0;
        trVertex.Lighting2 = 0;
        trVertex.Color = 0;
        trVertex.IsOnPortal = false;
        trVertex.Normal = new Vector3(0, 0, 0);

        if (ClassicFileFormat.Of(room.Level.Settings.GameVersion).HasColorInRoomVertices)
        {
            trVertex.Color = LevelCompilerClassicTR.PackColorTo32Bit(color);
        }
        else
        {
            var packed = LevelCompilerClassicTR.PackLightColor(color, room.Level.Settings);
            trVertex.Lighting1 = packed.Item1;
            trVertex.Lighting2 = packed.Item2;
        }

        return trVertex;
    }

    public override bool HasPlace(Room room, Vector3 position)
    {
        return IsShort(position.X) && IsShort(-(position.Y + room.WorldPos.Y)) && IsShort(position.Z);

        static bool IsShort(float value)
            => value is >= short.MinValue and <= short.MaxValue;
    }
}
