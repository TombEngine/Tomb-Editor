#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Compilers.Util;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light effect of a compiled room as both compilers work it out from the room's properties: the effect that stands for
/// <see cref="RoomLightEffect.Default"/>, the water scheme that sets the strength of the effect, the interpolation mode that stands for
/// <see cref="RoomLightInterpolationMode.Default"/>, and the portals through which the room looks at a water surface. Each compiler turns the effect
/// into the room flags and vertex effects of its file.
/// </summary>
/// <param name="Effect">The light effect of the room, <see cref="RoomLightEffect.Default"/> resolved.</param>
/// <param name="WaterScheme">The water scheme of the room.</param>
/// <param name="InterpolationMode">The light interpolation mode of the room, <see cref="RoomLightInterpolationMode.Default"/> resolved.</param>
/// <param name="WaterPortals">The floor portals of a dry room to a water or quicksand room, and the ceiling portals of a water or quicksand room to a
/// dry room.</param>
internal readonly record struct RoomLighting(RoomLightEffect Effect, byte WaterScheme, RoomLightInterpolationMode InterpolationMode,
    List<PortalInstance> WaterPortals)
{
    /// <summary>Works out the light effect of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="portals">The portals of the room.</param>
    /// <param name="waterGlows">Whether a water room glows by default; TR2 makes water glow by itself, so its water rooms keep the default.</param>
    public static RoomLighting Of(Room room, IEnumerable<PortalInstance> portals, bool waterGlows)
    {
        RoomProperties properties = room.Properties;
        RoomLightEffect effect = EffectOf(properties, waterGlows);

        var waterPortals = portals.Where(p => (properties.Type == RoomType.Normal && p.Direction == PortalDirection.Floor && PortalNeighbors.RoomBehind(p).Properties.Type >= RoomType.Water) ||
                                              (properties.Type >= RoomType.Water && p.Direction == PortalDirection.Ceiling && PortalNeighbors.RoomBehind(p).Properties.Type == RoomType.Normal)).ToList();

        RoomLightInterpolationMode interpolationMode = properties.LightInterpolationMode;

        if (interpolationMode == RoomLightInterpolationMode.Default)
            interpolationMode = properties.Type == RoomType.Water ? RoomLightInterpolationMode.NoInterpolate : RoomLightInterpolationMode.Interpolate;

        return new RoomLighting(effect, WaterSchemeOf(properties, effect, waterPortals), interpolationMode, waterPortals);
    }

    /// <summary>Gets the light effect of a room, with <see cref="RoomLightEffect.Default"/> resolved by the room type: water glows, quicksand moves.</summary>
    /// <param name="properties">The properties of the room.</param>
    /// <param name="waterGlows">Whether a water room glows by default; when it does not, a water room keeps <see cref="RoomLightEffect.Default"/>.</param>
    public static RoomLightEffect EffectOf(RoomProperties properties, bool waterGlows = true)
    {
        if (properties.LightEffect != RoomLightEffect.Default)
            return properties.LightEffect;

        return properties.Type switch
        {
            RoomType.Water => waterGlows ? RoomLightEffect.Glow : RoomLightEffect.Default,
            RoomType.Quicksand => RoomLightEffect.Movement,
            _ => RoomLightEffect.None
        };
    }

    /// <summary>Gets whether a room is filled with water or quicksand.</summary>
    /// <param name="properties">The properties of the room.</param>
    public static bool HoldsLiquid(RoomProperties properties)
        => properties.Type is RoomType.Water or RoomType.Quicksand;

    // A dry room above water whose effect is the default, mist or reflection takes its scheme from the first water room below it. Otherwise the
    // strength of the effect gives it. The scheme is a row of the water table of the engines (init_water_table). Row 1 has a negative brightness in an
    // unsigned byte, which draws the vertices white, so row 2 stands in for it. Rows 2 to 4 are a rising shimmer without a movement. Row 8 is the next
    // brighter one, with the weakest movement, while row 5 shimmers less than row 2.
    private static byte WaterSchemeOf(RoomProperties properties, RoomLightEffect effect, List<PortalInstance> waterPortals)
    {
        RoomLightEffect ownEffect = properties.LightEffect;

        if (waterPortals.Count > 0 && properties.Type < RoomType.Water &&
            (ownEffect == RoomLightEffect.Default || ownEffect == RoomLightEffect.Reflection || ownEffect == RoomLightEffect.Mist))
        {
            Room waterRoom = PortalNeighbors.RoomBehind(waterPortals.First());
            int scheme = (waterRoom.Properties.LightEffectStrength * 4) + properties.LightEffectStrength;

            return (byte)(scheme == 1 ? 2 : scheme);
        }

        return effect switch
        {
            RoomLightEffect.GlowAndMovement or RoomLightEffect.Movement or RoomLightEffect.None => (byte)(properties.LightEffectStrength * 5.0f),
            RoomLightEffect.Glow or RoomLightEffect.Mist => properties.LightEffectStrength switch
            {
                0 => 0,
                4 => 8,
                byte strength => (byte)(strength + 1)
            },
            _ => 0
        };
    }
}
