#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The rules of the classic compiler for the light at portals.</summary>
internal sealed class ClassicPortalLightRules(LevelSettings settings) : PortalLightRules<tr_room_vertex, uint>
{
    private readonly ClassicShadeColorRules _colors = ClassicShadeColorRules.For(settings);

    public override RoomGeometryRules<tr_room_vertex> Geometry => ClassicRoomGeometryRules.Instance;

    public override ShadeColorRules<uint> Colors => _colors;

    public override IEnumerable<Room?> RoomsInFileOrder(Level level)
        => level.GetRearrangedRooms();

    public override Vector3 PositionOf(tr_room_vertex vertex)
        => new(vertex.Position.X, vertex.Position.Y, vertex.Position.Z);

    public override uint ColorOf(tr_room_vertex vertex)
        => _colors.Read(vertex);

    public override int AlternateGroupOf(Room room)
        => (byte)(room.Alternated ? room.AlternateGroup : 0);

    public override IEnumerable<(PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)> PortalsOf(Room room)
        => ClassicRoomPortals.Of(room).Select(static portal => (portal.Instance, (IReadOnlyList<VectorInt3>)[.. portal.Vertices.Select(static corner => new VectorInt3(corner.X, corner.Y, corner.Z))]));
}
