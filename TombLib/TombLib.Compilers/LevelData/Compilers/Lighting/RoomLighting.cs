#nullable enable

using System.Collections.Generic;
using System.Linq;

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

        var waterPortals = portals.Where(p => (properties.Type == RoomType.Normal && p.Direction == PortalDirection.Floor && RoomBehind(p).Properties.Type >= RoomType.Water) ||
                                              (properties.Type >= RoomType.Water && p.Direction == PortalDirection.Ceiling && RoomBehind(p).Properties.Type == RoomType.Normal)).ToList();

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

    /// <summary>
    /// Gets the room that is behind a portal while the room of the portal is in the game. A portal names the base room behind it
    /// (<see cref="PortalInstance.AdjoiningRoom"/>), but a flip room is seen together with the flip rooms of its own group, or with all of them where the
    /// engine flips every group at once.
    /// </summary>
    /// <param name="portal">The portal, in a room of the level.</param>
    public static Room RoomBehind(PortalInstance portal)
    {
        Room room = portal.Room;
        Room behind = portal.AdjoiningRoom;

        if (!room.IsAlternate || behind.AlternateRoom is not { } flipRoom)
            return behind;

        LevelSettings settings = room.Level.Settings;
        bool flipsTogether = flipRoom.AlternateGroup == room.AlternateGroup || settings.Engine.Rooms.MaxFlipGroup(settings) == 0;

        return flipsTogether ? flipRoom : behind;
    }

    // A dry room above water whose effect is the default, mist or reflection takes its scheme from the first water room below it. Otherwise the
    // strength of the effect gives it. The classic engines break with a raw scheme of 1, so a glow of strength 0 has none.
    private static byte WaterSchemeOf(RoomProperties properties, RoomLightEffect effect, List<PortalInstance> waterPortals)
    {
        RoomLightEffect ownEffect = properties.LightEffect;

        if (waterPortals.Count > 0 && properties.Type < RoomType.Water &&
            (ownEffect == RoomLightEffect.Default || ownEffect == RoomLightEffect.Reflection || ownEffect == RoomLightEffect.Mist))
        {
            Room waterRoom = RoomBehind(waterPortals.First());
            return (byte)((waterRoom.Properties.LightEffectStrength * 4) + properties.LightEffectStrength);
        }

        return effect switch
        {
            RoomLightEffect.GlowAndMovement or RoomLightEffect.Movement or RoomLightEffect.None => (byte)(properties.LightEffectStrength * 5.0f),
            RoomLightEffect.Glow or RoomLightEffect.Mist => (byte)(properties.LightEffectStrength == 0 ? 0 : properties.LightEffectStrength + 1),
            _ => 0
        };
    }
}
