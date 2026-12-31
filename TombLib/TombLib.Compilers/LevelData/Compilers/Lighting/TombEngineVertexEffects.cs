#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// Writes the light effect of a room into its vertices in the TombEngine level format: how strongly they glow and move, which of them stay where they are, and
/// how the portals of the room change that.
/// </summary>
internal static class TombEngineVertexEffects
{
    /// <summary>
    /// Gives the vertices of a room their effects. A vertex that glows or moves already, from a merged static mesh, keeps the strength that it has. One that
    /// lies out of the sectors of the room gets none.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="lighting">The light effect of the room.</param>
    /// <param name="vertices">The vertices of the room.</param>
    public static void Assign(Room room, RoomLighting lighting, List<TombEngineVertex> vertices)
    {
        List<PortalSurface> portalSurfaces = [.. room.PortalsCache.Select(portal => new PortalSurface(portal))];

        foreach (TombEngineVertex vertex in vertices)
        {
            int x = (int)(vertex.Position.X / Level.SectorSizeUnit);
            int z = (int)(vertex.Position.Z / Level.SectorSizeUnit);

            if (x <= 0 || z <= 0 || x >= room.NumXSectors || z >= room.NumZSectors)
                continue;

            SetEffectsAtPortals(room, lighting, portalSurfaces, vertex, x, z, out bool allowGlow);

            if (lighting.Effect is RoomLightEffect.Movement or RoomLightEffect.GlowAndMovement)
                vertex.SetEffects(room, RoomLightEffect.Movement);

            if (allowGlow && lighting.Effect is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement)
                vertex.SetEffects(room, RoomLightEffect.Glow);
        }
    }

    // Sets the effects that a vertex has from the portals it lies on, and whether they leave it the glow of the room.
    private static void SetEffectsAtPortals(Room room, RoomLighting lighting, List<PortalSurface> portalSurfaces, TombEngineVertex vertex, int x, int z,
        out bool allowGlow)
    {
        allowGlow = true;

        RoomLightEffect effect = lighting.Effect;
        var position = new VectorInt3((int)vertex.Position.X, (int)vertex.Position.Y, (int)vertex.Position.Z);

        foreach (PortalSurface surface in portalSurfaces)
        {
            PortalInstance portal = surface.Portal;
            RoomProperties behind = surface.RoomBehind.Properties;
            PortalCorner corner = PortalCorner.Of(room, portal.Direction, x, z);

            // The opening stays closed when its vertices do not move.
            if (surface.Contains(position))
                vertex.Locked = true;

            // The surface of the water moves, up to its edge. The sectors of other portals beside this one count too.
            if (lighting.WaterPortals.Contains(portal) && surface.IsLevelOffEdge(position) && corner.IsOpenSurface)
            {
                vertex.Locked = false;
                vertex.SetEffects(room, RoomLightEffect.Movement);
            }

            if (effect == RoomLightEffect.Mist && portal.Direction == PortalDirection.Floor && corner.IsTraversable)
            {
                if (surface.ContainsInside(position))
                {
                    vertex.SetEffects(room, RoomLightEffect.Glow);
                    break;
                }
            }
            else if (effect == RoomLightEffect.Reflection && portal.Direction == PortalDirection.Floor
                && RoomLighting.HoldsLiquid(room.Properties) != RoomLighting.HoldsLiquid(behind))
            {
                if (surface.Contains(position))
                {
                    vertex.SetEffects(room, RoomLightEffect.Glow);
                    break;
                }
            }

            if (effect is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement && surface.Contains(position)
                && (lighting.InterpolationMode != RoomLightInterpolationMode.NoInterpolate || GlowsWithOtherStrength(behind, room.Properties)))
            {
                // The light is matched at this portal, or the room behind glows with another strength.
                allowGlow = false;
            }
        }
    }

    private static bool GlowsWithOtherStrength(RoomProperties behind, RoomProperties own)
        => RoomLighting.EffectOf(behind) is RoomLightEffect.Glow or RoomLightEffect.GlowAndMovement && behind.LightEffectStrength != own.LightEffectStrength;
}
