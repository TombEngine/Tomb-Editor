#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// What a light of a type does in the compiled level of a game version, as the level compilers treat it: whether it is baked into the vertex colors of the rooms, whether the game gets it as a
/// light for moveables, and what the engine ignores.
/// </summary>
/// <remarks>
/// <para>
/// The baked light comes from <see cref="RoomGeometry"/>, which the compilers of every game version run (<c>Room.RebuildLighting</c>): every type but the fog bulb is baked when its
/// <see cref="LightInstance.IsStaticallyUsed"/> switch is on. The lights for moveables are what the compilers write into the rooms when <see cref="LightInstance.IsDynamicallyUsed"/> is on:
/// the classic compiler writes point lights for every version, sun lights from TR3, and spot, shadow and fog bulb lights from TR4 (it drops the others); the Tomb Engine compiler writes every
/// type. No compiler writes an effect light, which is only baked.
/// </para>
/// <para>
/// TR1 and TR2 store the room lighting in gray and their lights for moveables have no color, so only the brightness of a color counts there. In TR4 (and TRNG) a fog bulb takes its density from its
/// intensity and ignores its color.
/// </para>
/// </remarks>
/// <param name="Available">Whether the type does anything in the game version; a fog bulb before TR4 does nothing.</param>
/// <param name="BakedIntoRooms">Whether the light is baked into the vertex colors of the rooms when its static switch is on.</param>
/// <param name="LightsMoveables">Whether the game gets the light for its moveables when its dynamic switch is on.</param>
/// <param name="Notes">What the game version ignores or changes, in plain words; empty when nothing.</param>
public sealed record LightEngineSupport(bool Available, bool BakedIntoRooms, bool LightsMoveables, IReadOnlyList<string> Notes)
{
    /// <summary>Tells what a light of a type does in a game version.</summary>
    /// <param name="type">The type of the light.</param>
    /// <param name="version">The game version of the level.</param>
    /// <returns>The support.</returns>
    public static LightEngineSupport For(LightType type, TRVersion.Game version)
    {
        TRVersion.Game native = version.Native();
        bool lightsMoveables = type switch
        {
            LightType.Effect => false,
            _ when native == TRVersion.Game.TombEngine => true,
            LightType.Point => true,
            LightType.Sun => native >= TRVersion.Game.TR3,
            _ => native >= TRVersion.Game.TR4
        };

        bool baked = type is not LightType.FogBulb;
        var notes = new List<string>();

        if (!baked && !lightsMoveables)
            notes.Add($"A {Name(type)} does nothing in {version}: the compiler drops it before TR4.");
        else if (!lightsMoveables && type is not LightType.Effect)
            notes.Add($"A {Name(type)} does not light moveables in {version}: it is only baked into the rooms.");

        if (type is LightType.Effect)
            notes.Add("An effect light is only baked into the rooms; it never lights moveables.");

        if (type is LightType.FogBulb && lightsMoveables)
            notes.Add("A fog bulb is not baked into the rooms; the game draws it as fog around its position.");

        if (native <= TRVersion.Game.TR2)
            notes.Add($"{version} lights rooms in gray and gives moveables no light color: only the brightness of the color counts.");

        if (type is LightType.FogBulb && native == TRVersion.Game.TR4)
            notes.Add($"{version} takes the density of a fog bulb from its intensity and ignores its color.");

        return new LightEngineSupport(baked || lightsMoveables, baked, lightsMoveables, notes);
    }

    private static string Name(LightType type)
        => type switch
        {
            LightType.Point => "point light",
            LightType.Shadow => "shadow light",
            LightType.Spot => "spot light",
            LightType.Effect => "effect light",
            LightType.Sun => "sun light",
            _ => "fog bulb"
        };
}
