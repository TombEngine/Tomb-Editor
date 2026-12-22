#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Lighting;

namespace TombLib.LevelData.Engines;

/// <summary>What the lights of a room do in an engine.</summary>
/// <remarks>
/// A light can be baked into the vertex colors of the rooms, and the game can get it for its moveables. The baked light comes from <see cref="RoomGeometry"/>, which the compilers of every
/// engine run (<c>Room.RebuildLighting</c>) for the types of <see cref="LightTypeTraits.IsBaked"/>. The lights for moveables are what the compiler writes into the rooms.
/// </remarks>
public sealed record LightRules
{
    /// <summary>
    /// Gets the types that the game gets for its moveables when <see cref="LightInstance.IsDynamicallyUsed"/> is on. The compiler drops the other types. No engine gets effect lights.
    /// </summary>
    public required IReadOnlyList<LightType> MoveableLights { get; init; }

    /// <summary>Gets the types that can cast dynamic shadows.</summary>
    public required IReadOnlyList<LightType> DynamicShadowCasters { get; init; }

    /// <summary>
    /// Gets a value indicating whether the light has a color. Without it the rooms are lit in gray and the lights for moveables have no color, so only the brightness of a color counts.
    /// </summary>
    public required bool HasColor { get; init; }

    /// <summary>
    /// Gets a value indicating whether a fog bulb has a color. A fog bulb without one takes its density from its intensity. An engine without fog bulbs answers no.
    /// </summary>
    public required bool HasFogBulbColor { get; init; }

    /// <summary>Tells whether the game gets the lights of a type for its moveables.</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="true"/> for the types of <see cref="MoveableLights"/>.</returns>
    public bool LightsMoveables(LightType type)
        => MoveableLights.Contains(type);

    /// <summary>Tells whether a type does anything: whether it is baked or the game gets it.</summary>
    /// <param name="type">The type of the light.</param>
    /// <returns><see langword="false"/> for a fog bulb in an engine that has none.</returns>
    public bool IsAvailable(LightType type)
        => LightTypeTraits.IsBaked(type) || LightsMoveables(type);
}
