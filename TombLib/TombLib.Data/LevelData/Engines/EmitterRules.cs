#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines;

/// <summary>The invisible moveables of an engine that send out fire, smoke, water or flies, and the sprites that the game draws them with.</summary>
public sealed record EmitterRules
{
    /// <summary>Gets the family of games whose fire and smoke the emitters have.</summary>
    public required EmitterStyle Style { get; init; }

    /// <summary>Gets the sprite sequence of a plain fire.</summary>
    public required uint FireSprites { get; init; }

    /// <summary>Gets the sprite sequence of the jets and the smoke.</summary>
    public required uint SparkSprites { get; init; }

    /// <summary>Gets the sprite sequence of the waterfall emitter, or <see langword="null"/> when the game has none.</summary>
    public uint? WaterfallSprites { get; init; }

    /// <summary>Gets the sprite sequence of the firefly emitter, or <see langword="null"/> when the game has none.</summary>
    public uint? FireflySprites { get; init; }

    /// <summary>Gets the emitters by their slot.</summary>
    public required IReadOnlyDictionary<uint, EmitterKind> Slots { get; init; }
}
