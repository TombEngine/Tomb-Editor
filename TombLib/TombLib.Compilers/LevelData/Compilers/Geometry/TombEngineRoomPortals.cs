#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The portals of a room as the TombEngine compiler writes them: the portals to one adjoining room through one wall, the floor or the ceiling are one portal.
/// </summary>
internal static class TombEngineRoomPortals
{
    private static readonly PortalBuilder s_builder = new(TombEnginePortalRules.Instance);

    /// <summary>
    /// Gets the compiled portals of a room, in the order of the level file, each with the editor portal that it stands for: the first one of those that are joined.
    /// </summary>
    /// <param name="room">The room.</param>
    public static List<(PortalInstance Instance, PortalQuad Quad)> Of(Room room)
    {
        var portals = new List<(PortalInstance Instance, PortalQuad Quad)>();

        foreach (PortalInstance portal in PortalBuilder.PortalsInSectorOrder(room))
        {
            foreach (PortalQuad quad in s_builder.Quads(room, portal))
            {
                int index = portals.FindIndex(other => other.Instance.AdjoiningRoom == portal.AdjoiningRoom && other.Instance.Direction == portal.Direction);

                if (index < 0)
                    portals.Add((portal, quad));
                else
                    portals[index] = (portals[index].Instance, Join(portals[index].Quad, quad, portal.Direction));
            }
        }

        return portals;
    }

    // One portal over the box that holds two. A joined floor or ceiling portal is level, at the lowest point of a floor and the highest point of a ceiling, so its normal points
    // straight up or down: TombEngine tests a portal for facing the camera with its normal and its first corner.
    private static PortalQuad Join(PortalQuad first, PortalQuad second, PortalDirection direction)
    {
        IEnumerable<VectorInt3> corners = first.Vertices.Concat(second.Vertices);

        int xMin = corners.Min(corner => corner.X);
        int yTop = corners.Min(corner => corner.Y);
        int zMin = corners.Min(corner => corner.Z);
        int xMax = corners.Max(corner => corner.X);
        int yBottom = corners.Max(corner => corner.Y);
        int zMax = corners.Max(corner => corner.Z);

        return direction switch
        {
            PortalDirection.WallPositiveX => first with { Vertices = [new(xMax, yTop, zMax), new(xMax, yTop, zMin), new(xMax, yBottom, zMin), new(xMax, yBottom, zMax)] },
            PortalDirection.WallNegativeX => first with { Vertices = [new(xMin, yTop, zMin), new(xMin, yTop, zMax), new(xMin, yBottom, zMax), new(xMin, yBottom, zMin)] },
            PortalDirection.WallPositiveZ => first with { Vertices = [new(xMin, yTop, zMax), new(xMax, yTop, zMax), new(xMax, yBottom, zMax), new(xMin, yBottom, zMax)] },
            PortalDirection.WallNegativeZ => first with { Vertices = [new(xMax, yTop, zMin), new(xMin, yTop, zMin), new(xMin, yBottom, zMin), new(xMax, yBottom, zMin)] },
            PortalDirection.Floor => new PortalQuad([new(xMax, yBottom, zMax), new(xMin, yBottom, zMax), new(xMin, yBottom, zMin), new(xMax, yBottom, zMin)], new VectorInt3(0, -1, 0)),
            PortalDirection.Ceiling => new PortalQuad([new(xMax, yTop, zMin), new(xMin, yTop, zMin), new(xMin, yTop, zMax), new(xMax, yTop, zMax)], new VectorInt3(0, 1, 0)),
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "The portal has an unknown direction.")
        };
    }
}
