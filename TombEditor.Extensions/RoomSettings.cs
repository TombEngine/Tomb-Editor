using System;
using System.Numerics;

namespace TombEditor.Extensions;

/// <summary>
/// How a room looks, sounds and plays, as in the room options. In what was read, a value that the engine of the level does not have is <see langword="null"/>. In a change, <see langword="null"/> leaves the value as it is, so the settings of one
/// room can be given to another one.
/// </summary>
public sealed record RoomSettings
{
    /// <summary>Gets the ambient light: red, green and blue, each from 0 to 2, where 1 is the normal brightness. An engine without colored light takes only grays, from 0 to 1.</summary>
    public Vector3? AmbientLight { get; init; }

    /// <summary>Gets the type.</summary>
    public LevelRoomType? Type { get; init; }

    /// <summary>Gets how strong the rain or the snow is, from 1 to 4, for these two types alone. A room that gets another type loses it, and one that becomes a room with rain or snow has 1 without it.</summary>
    public int? WeatherStrength { get; init; }

    /// <summary>Gets the effect on the light and the vertices.</summary>
    public LevelRoomEffect? Effect { get; init; }

    /// <summary>Gets how strong the effect is, from 0 to 4.</summary>
    public int? EffectStrength { get; init; }

    /// <summary>Gets how the light at the portals goes over into the next room.</summary>
    public LevelPortalShade? PortalShade { get; init; }

    /// <summary>Gets all flags, which replace the ones that the room has. A flag that the engine does not have can stay or go, but not come.</summary>
    public LevelRoomFlags? Flags { get; init; }

    /// <summary>Gets the reverb: the place in the list of the room options, from 0 for none.</summary>
    public int? Reverb { get; init; }

    /// <summary>Gets whether the editor hides the room. The game does not know it.</summary>
    public bool? IsHidden { get; init; }
}

/// <summary>
/// The types of a room. A later version can add some.
/// </summary>
public enum LevelRoomType
{
    /// <summary>A dry room.</summary>
    Normal,

    /// <summary>A room full of water.</summary>
    Water,

    /// <summary>A room full of quicksand.</summary>
    Quicksand,

    /// <summary>A room with rain.</summary>
    Rain,

    /// <summary>A room with snow.</summary>
    Snow
}

/// <summary>
/// The effects of a room. A later version can add some.
/// </summary>
public enum LevelRoomEffect
{
    /// <summary>None.</summary>
    None,

    /// <summary>The usual one for the type of the room and the rooms around it.</summary>
    Default,

    /// <summary>The reflections of water.</summary>
    Reflection,

    /// <summary>The vertices glow.</summary>
    Glow,

    /// <summary>The vertices move. In a level for TR2 the light flickers.</summary>
    Movement,

    /// <summary>The vertices move and glow. In a level for TR2 the light sets like the sun.</summary>
    GlowAndMovement,

    /// <summary>Mist over water.</summary>
    Mist
}

/// <summary>
/// How the light of two rooms meets at a portal. A later version can add some.
/// </summary>
public enum LevelPortalShade
{
    /// <summary>As usual for the two rooms.</summary>
    Default,

    /// <summary>The light goes over smoothly.</summary>
    Smooth,

    /// <summary>Each room keeps its light.</summary>
    Sharp
}

/// <summary>
/// The flags of a room. A later version can add some.
/// </summary>
[Flags]
public enum LevelRoomFlags
{
    /// <summary>It has none.</summary>
    None = 0,

    /// <summary>The sky is seen through the room.</summary>
    Sky = 1,

    /// <summary>The wind moves hair and other things.</summary>
    Wind = 1 << 1,

    /// <summary>The room is cold: the breath of Lara can be seen. In TRNG and Tomb Engine, cold water also hurts her.</summary>
    Cold = 1 << 2,

    /// <summary>The room hurts Lara.</summary>
    Damage = 1 << 3,

    /// <summary>Enemies do not look for a way through the room.</summary>
    NoPathfinding = 1 << 4,

    /// <summary>The room shows no lens flare. In TR5 and Tomb Engine, some enemies of TR5 also take it for a room with gas.</summary>
    NoLensFlare = 1 << 5,

    /// <summary>A water room shows no caustics.</summary>
    NoCaustics = 1 << 6
}
