#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>The invisible moveables of an engine that send out fire or smoke, and the sprites that the game draws it with.</summary>
public sealed record EmitterRules
{
    /// <summary>Gets the family of games whose fire and smoke the emitters have.</summary>
    public required EmitterStyle Style { get; init; }

    /// <summary>Gets the sprite sequence of a plain fire.</summary>
    public required uint FireSprites { get; init; }

    /// <summary>Gets the sprite sequence of the jets and the smoke.</summary>
    public required uint SparkSprites { get; init; }

    /// <summary>Gets the emitters by their slot.</summary>
    public required IReadOnlyDictionary<uint, EmitterKind> Slots { get; init; }
}
