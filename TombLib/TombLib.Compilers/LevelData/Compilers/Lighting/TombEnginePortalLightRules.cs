#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The rules of the TombEngine compiler for the light at portals.</summary>
internal sealed class TombEnginePortalLightRules : PortalLightRules<TombEngineVertex, Vector3>
{
    public override RoomGeometryRules<TombEngineVertex> Geometry => TombEngineRoomGeometryRules.Instance;

    public override ShadeColorRules<Vector3> Colors => TombEngineShadeColorRules.Instance;

    // The option that sorts the rooms by height is one of the classic compiler.
    public override IEnumerable<Room?> RoomsInFileOrder(Level level)
        => level.Rooms;

    public override Vector3 PositionOf(TombEngineVertex vertex)
        => vertex.Position;

    public override Vector3 ColorOf(TombEngineVertex vertex)
        => vertex.Color;

    public override int AlternateGroupOf(Room room)
        => room.Alternated ? room.AlternateGroup : -1;

    public override IEnumerable<(PortalInstance Instance, IReadOnlyList<VectorInt3> Corners)> PortalsOf(Room room)
        => TombEngineRoomPortals.Of(room).Select(static portal => (portal.Instance, (IReadOnlyList<VectorInt3>)portal.Quad.Vertices));
}
