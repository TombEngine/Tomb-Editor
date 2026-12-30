#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Engines;

/// <summary>What the rooms of an engine can have: their types, flags, light effect, reverb and flip groups.</summary>
public sealed record RoomRules
{
    /// <summary>The highest strength of the light effect of a room, in every engine that has one.</summary>
    public const int MaxEffectStrength = 4;

    /// <summary>The highest strength of a rain or snow room as it is stored; the room options panel shows it plus one, from 1 to 4.</summary>
    public const int MaxWeatherStrength = 3;

    /// <summary>Gets the types that a room can be given, in the order they are offered. An engine that sets rain and snow by triggers or the script does not list them.</summary>
    public required IReadOnlyList<RoomType> Types { get; init; }

    /// <summary>Gets a value indicating whether a room has a light effect with a strength.</summary>
    public required bool HasLightEffect { get; init; }

    /// <summary>
    /// Gets a value indicating whether two of the light effects of a room are a flicker and a sunset, as the room options panel names them. In the other engines the same numbers make the vertices move, and move and glow.
    /// </summary>
    public required bool HasFlickerAndSunset { get; init; }

    /// <summary>
    /// Gets a value indicating whether the original game shows nothing of the light effect that a room can have, as TR5.
    /// </summary>
    public required bool IgnoresLightEffect { get; init; }

    /// <summary>Gets a value indicating whether the engine makes the vertices of a water room glow by itself. A level then holds no glow for a water room that has the default light effect.</summary>
    public required bool GlowsWaterItself { get; init; }

    /// <summary>
    /// Gets a value indicating whether each vertex of a room can move and glow by itself, so that a static mesh that is merged into the room keeps the effects of its own vertices.
    /// </summary>
    public required bool HasVertexEffects { get; init; }

    /// <summary>
    /// Gets a value indicating whether a room of a level file has a reverb. Not every game with such a file plays it: see <see cref="Reverb"/>.
    /// </summary>
    public required bool HasReverb { get; init; }

    /// <summary>Gets which games play the reverb of a room. It means nothing where <see cref="HasReverb"/> is <see langword="false"/>.</summary>
    public required ReverbSupport Reverb { get; init; }

    /// <summary>
    /// Gets the number of reverbs that a room of a level can be given; a reverb is a number from 0 to one less. An engine without reverb still has a number here, so ask <see cref="HasReverb"/> first.
    /// </summary>
    public required Func<LevelSettings, int> ReverbCount { get; init; }

    /// <summary>Gets a value indicating whether the engine plays the reverb "Pipe" as "Large", because it has no reverb of its own for it.</summary>
    public required bool PlaysPipeAsLarge { get; init; }

    /// <summary>
    /// Gets the highest flip group that a command takes and lists for a level. The groups are numbered from 0. It is 0 where a trigger flips all rooms with a flip room together, whatever its number
    /// (<see cref="TriggerRules.MaxFlipMap"/>).
    /// </summary>
    public required Func<LevelSettings, int> MaxFlipGroup { get; init; }

    /// <summary>
    /// Tells whether a flip map of a level turns every room with a flip room, whatever its group. So do the first three games, and TRX without <see cref="LevelSettings.TrxUseAlternateGroups"/>
    /// (<c>Room_GetFlipGroup</c>).
    /// </summary>
    public required Func<LevelSettings, bool> FlipsAllRooms { get; init; }

    /// <summary>
    /// Gets the highest flip group that the room options panel offers. The panel does not look at <see cref="LevelSettings.TrxUseAlternateGroups"/>, so for a level with that option on it offers
    /// more groups than <see cref="MaxFlipGroup"/>.
    /// </summary>
    public required int MaxFlipGroupInRoomPanel { get; init; }

    /// <summary>
    /// Gets a value indicating whether a room can show the sky and be outside. TR1 knows neither; its level file holds them all the same.
    /// </summary>
    public required bool HasSkyAndOutside { get; init; }

    /// <summary>Gets a value indicating whether a room can turn the lens flare off.</summary>
    public required bool HasLensFlareSwitch { get; init; }

    /// <summary>Gets a value indicating whether a room can be cold.</summary>
    public required bool HasCold { get; init; }

    /// <summary>Gets a value indicating whether a room can hurt Lara.</summary>
    public required bool HasDamage { get; init; }

    /// <summary>Gets a value indicating whether a room can turn its caustics off.</summary>
    public required bool HasCausticsSwitch { get; init; }

    /// <summary>
    /// Gets a value indicating whether floor and ceiling portals can lead to every room. In the other engines the sector has one byte for the room, so only the first rooms can be reached, up to
    /// <see cref="TombLib.Wad.Catalog.Limit.RoomSafeCount"/>. TRX has the same byte in its level file and gets the rooms above it beside the file.
    /// </summary>
    public required bool HasVerticalPortalsToEveryRoom { get; init; }

    /// <summary>
    /// Gets a sentence about games with more places for the vertices of a room than <see cref="TombLib.Wad.Catalog.Limit.RoomVertexCount"/> says, for the warning of the compiler. It is
    /// <see langword="null"/> where no such game is known.
    /// </summary>
    public required string? MoreRoomVerticesNote { get; init; }

    /// <summary>Gives the highest strength of a room of a type.</summary>
    /// <param name="type">The room type.</param>
    /// <returns><see cref="MaxWeatherStrength"/> for rain and snow where a room can be given them; 0 for every other type.</returns>
    public int MaxTypeStrength(RoomType type)
        => type is RoomType.Rain or RoomType.Snow && Types.Contains(type) ? MaxWeatherStrength : 0;
}
