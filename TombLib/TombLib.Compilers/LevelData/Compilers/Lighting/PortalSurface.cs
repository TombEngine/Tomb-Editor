#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Compilers.Util;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The opening of a portal, against which both compilers test the vertices of a room to give them a light effect. A wall portal is open over the whole
/// height of the wall; a floor or ceiling portal lies in the planes of its open sectors, whatever the heights of the other sectors of the room are.
/// </summary>
internal sealed class PortalSurface
{
    private static readonly PortalBuilder s_planeBuilder = new(TombEnginePortalRules.Instance);

    // The planes of a floor or ceiling portal in world units, most often one, with the sectors in them; null for a wall portal.
    private readonly List<PortalPlaneArea>? _planes;
    private readonly int _roomHeight;

    /// <summary>Reads the opening of a portal.</summary>
    /// <param name="portal">The portal, in a room of the level.</param>
    public PortalSurface(PortalInstance portal)
    {
        Portal = portal;
        RoomBehind = PortalNeighbors.RoomBehind(portal);
        _roomHeight = portal.Room.Position.Y;

        if (portal.Direction is PortalDirection.Floor or PortalDirection.Ceiling)
            _planes = s_planeBuilder.FloorCeilingPlanes(portal.Room, portal);
    }

    /// <summary>Gets the portal.</summary>
    public PortalInstance Portal { get; }

    /// <summary>Gets the room that is seen through the portal.</summary>
    public Room RoomBehind { get; }

    /// <summary>Gets whether a vertex is in the opening of the portal, its edge included.</summary>
    /// <param name="position">The position of the vertex in the room, with the height of the level and Y down.</param>
    public bool Contains(VectorInt3 position)
        => (Portal.IsOnEdge(position) || Portal.IsInside(position)) && IsOnPlane(position, inItsSectors: true);

    /// <summary>Gets whether a vertex is in the opening of the portal, but not on its edge.</summary>
    /// <param name="position">The position of the vertex in the room, with the height of the level and Y down.</param>
    public bool ContainsInside(VectorInt3 position)
        => Portal.IsInside(position) && IsOnPlane(position, inItsSectors: true);

    /// <summary>
    /// Gets whether a vertex is at the height of the opening and not on the edge of the portal. It can also be beside the portal, in the opening of
    /// another one.
    /// </summary>
    /// <param name="position">The position of the vertex in the room, with the height of the level and Y down.</param>
    public bool IsLevelOffEdge(VectorInt3 position)
        => !Portal.IsOnEdge(position) && IsOnPlane(position, inItsSectors: false);

    // Whether a vertex lies in a plane of the opening, and when asked also over or on the edge of the sectors that have the plane.
    private bool IsOnPlane(VectorInt3 position, bool inItsSectors)
    {
        if (_planes is null)
            return true;

        double x = position.X / (double)Level.SectorSizeUnit;
        double z = position.Z / (double)Level.SectorSizeUnit;

        foreach ((PortalPlane plane, RectangleInt2 area) in _planes)
        {
            if (inItsSectors && (x < area.X0 || x > area.X1 + 1 || z < area.Y0 || z > area.Y1 + 1))
                continue;

            int height = (int)Math.Round(plane.Height + (x * plane.SlopeX) + (z * plane.SlopeZ));

            if (position.Y == -(_roomHeight + height))
                return true;
        }

        return false;
    }
}
