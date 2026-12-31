#nullable enable

using TombLib.Wad.Catalog;

namespace TombLib.LevelData.Engines;

/// <summary>What the sounds of an engine need in a level: where their samples are, and how many numbers they can have.</summary>
public sealed record SoundRules
{
    /// <summary>
    /// Gets a value indicating whether the samples are in one file for all levels of the game (MAIN.SFX), of which a level names the samples that it plays. The other engines get the samples with the
    /// level.
    /// </summary>
    public required bool HasMainSfx { get; init; }

    /// <summary>Gets a value indicating whether a level without any sound sample is a fault, which may crash the game.</summary>
    public required bool NeedsSamples { get; init; }

    /// <summary>
    /// Gets a value indicating whether the numbers of the sounds are divided into areas, each with its own purpose and numbers. The level settings window shows the area of a sound and its number there.
    /// </summary>
    public required bool HasAreas { get; init; }

    /// <summary>Gets the limit that says how many numbers of sounds the sound map of a level has.</summary>
    public required Limit MapLimit { get; init; }

    /// <summary>Gets a value indicating whether the sound map grows when a sound has a higher number than <see cref="MapLimit"/> allows. Without it such a sound is left out.</summary>
    public required bool HasGrowingMap { get; init; }

    /// <summary>
    /// Gets a value indicating whether the motorboat and the rubber boat play sounds with numbers of their own. A sound catalog of TR4 has them under other numbers, so the compiler copies them.
    /// </summary>
    public required bool HasOwnBoatSounds { get; init; }
}
