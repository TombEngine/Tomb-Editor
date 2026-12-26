#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// Writes the light effect of a room into the attributes of its vertices in the classic level formats: which vertices move and glow, and how the portals of
/// the room change that.
/// </summary>
internal static class ClassicVertexEffects
{
    /// <summary>The attribute of a vertex that moves.</summary>
    public const ushort Movement = 0x2000;

    /// <summary>The attribute of a vertex that glows.</summary>
    public const ushort Glow = 0x4000;

    // The attribute of a vertex that must stay where it is, in the files that have it.
    private const ushort NoMovement = 0x8000;

    // The strength in a TR2 vertex that shows no effect.
    private const ushort NoStrength = 16;

    /// <summary>
    /// Gives the vertices of a room their attributes. A vertex that has some already, from a merged static mesh, keeps them where the room has no effect.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="lighting">The light effect of the room.</param>
    /// <param name="format">The level file.</param>
    /// <param name="vertices">The vertices of the room.</param>
    public static void Assign(Room room, RoomLighting lighting, ClassicFileFormat format, List<tr_room_vertex> vertices)
    {
        List<PortalSurface> portalSurfaces = [.. room.Portals.Select(portal => new PortalSurface(portal))];

        for (int i = 0; i < vertices.Count; ++i)
        {
            tr_room_vertex vertex = vertices[i];

            // The attributes of a merged static mesh stay only in a room without an effect: the renderers of the engines let vertices with different
            // attributes run out of step, which shows in the reflections of the water.
            if (lighting.Effect == RoomLightEffect.None && vertex.Attributes != 0)
                continue;

            vertex.Attributes = AttributesOf(room, lighting, format, portalSurfaces, vertex.Position);
            vertices[i] = vertex;
        }
    }

    private static ushort AttributesOf(Room room, RoomLighting lighting, ClassicFileFormat format, List<PortalSurface> portalSurfaces, tr_vertex position)
    {
        ushort attributes = AttributesAtPortals(room, lighting, format, portalSurfaces, position, out bool allowMovement, out bool allowGlow);

        if (allowMovement && lighting.Effect is RoomLightEffect.Movement or RoomLightEffect.GlowAndMovement)
            attributes |= Movement;

        if (allowGlow && lighting.Effect is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement)
            attributes |= Glow;

        if (format.HasLightStrengthInRoomVertices)
            attributes = StrengthOf(room, attributes, allowMovement);

        if (format.HasNoMovementFlagInRoomVertices && !allowMovement)
            attributes |= NoMovement;

        return attributes;
    }

    // The attributes that a vertex has from the portals it lies on, and whether they leave it the effect of the room.
    private static ushort AttributesAtPortals(Room room, RoomLighting lighting, ClassicFileFormat format, List<PortalSurface> portalSurfaces,
        tr_vertex vertexPosition, out bool allowMovement, out bool allowGlow)
    {
        ushort attributes = 0;

        allowMovement = true;
        allowGlow = true;

        int x = vertexPosition.X / (int)Level.SectorSizeUnit;
        int z = vertexPosition.Z / (int)Level.SectorSizeUnit;

        // Imported geometry can lie out of the room.
        if (x <= 0 || z <= 0 || x >= room.NumXSectors || z >= room.NumZSectors)
            return attributes;

        RoomLightEffect effect = lighting.Effect;
        var position = new VectorInt3(vertexPosition.X, vertexPosition.Y, vertexPosition.Z);

        foreach (PortalSurface surface in portalSurfaces)
        {
            PortalInstance portal = surface.Portal;
            RoomProperties behind = surface.RoomBehind.Properties;
            RoomLightEffect effectBehind = RoomLighting.EffectOf(behind);
            PortalCorner corner = PortalCorner.Of(room, portal.Direction, x, z);

            // The surface of the water moves, up to its edge. The sectors of other portals beside this one count too.
            if (lighting.WaterPortals.Contains(portal) && surface.IsLevelOffEdge(position) && corner.IsOpenSurface)
                attributes |= Movement;

            if (effect == RoomLightEffect.Mist && portal.Direction == PortalDirection.Floor && corner.IsTraversable)
            {
                if (surface.ContainsInside(position))
                {
                    attributes |= Glow;
                    break;
                }
            }
            else if (effect == RoomLightEffect.Reflection && portal.Direction == PortalDirection.Floor
                && RoomLighting.HoldsLiquid(room.Properties) != RoomLighting.HoldsLiquid(behind))
            {
                if (surface.Contains(position))
                {
                    attributes |= Glow;
                    break;
                }
            }
            else if (effect is RoomLightEffect.Movement or RoomLightEffect.GlowAndMovement || format.HasNoMovementFlagInRoomVertices)
            {
                // The opening stays closed when its vertices do not move, unless the room behind moves in the same way.
                if (surface.Contains(position) && !(effectBehind == effect && behind.LightEffectStrength == room.Properties.LightEffectStrength))
                    allowMovement = false;
            }

            // Where the light is matched at the portals, the vertices there do not glow, unless the room behind glows in the same way.
            if (effect is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement && lighting.InterpolationMode != RoomLightInterpolationMode.NoInterpolate
                && surface.Contains(position)
                && !(effectBehind is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement && behind.LightEffectStrength == room.Properties.LightEffectStrength))
            {
                allowGlow = false;
            }
        }

        return attributes;
    }

    // TR2 has a strength instead of flags: up to 15 for a glow or a flicker, 16 for none and up to 30 for a sunset. The first editors took the strength from
    // a light object; here the whole room has one.
    private static ushort StrengthOf(Room room, ushort attributes, bool allowMovement)
    {
        RoomProperties properties = room.Properties;

        // The vertices at a portal have no strength, so that the light does not break off there.
        if (properties.LightEffect == RoomLightEffect.Sunset)
            return allowMovement ? (ushort)(17 + properties.LightEffectStrength * 3.25f) : NoStrength;

        if (properties.LightEffect == RoomLightEffect.None)
            return 0;

        return (attributes & (Glow | Movement)) != 0 ? (ushort)(16 - properties.LightEffectStrength * 3.0f) : NoStrength;
    }
}
