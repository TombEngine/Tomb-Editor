using System;
using System.Collections.Generic;
using System.Linq;

namespace SoundTool.Extensions;

/// <summary>
/// The content of a catalog as it was when it was read. It does not follow later changes.
/// </summary>
/// <param name="Sounds">The sounds, by id.</param>
/// <param name="Revision">The revision of the catalog (<see cref="IOpenCatalog.Revision"/>) that this is.</param>
public sealed record SoundCatalog(IReadOnlyList<CatalogSound> Sounds, long Revision)
{
    /// <summary>Gets the full path of the XML file that the catalog is saved to, or <see langword="null"/> while it has none.</summary>
    public string? FileName { get; init; }

    /// <summary>Gets a value indicating whether the catalog has changes that are not in the file.</summary>
    public bool HasUnsavedChanges { get; init; }
}

/// <summary>
/// A sound of a catalog. Without other values it is what the user gets for a new sound.
/// </summary>
/// <remarks>Two sounds are equal when all of their values are, with the same samples in the same order, so comparing two reads shows what changed.</remarks>
/// <param name="Id">The number by which the engine knows the sound. In a file that was made by another program, two sounds can have the same one.</param>
public sealed record CatalogSound(int Id)
{
    /// <summary>Gets the name.</summary>
    public string Name { get; init; } = "NEW_SOUND";

    /// <summary>Gets the volume in percent of the volume of the sample, from 0 to 100.</summary>
    public int Volume { get; init; } = 100;

    /// <summary>Gets how much higher or lower than the sample the sound is played, in percent from -100 to 100.</summary>
    public int Pitch { get; init; }

    /// <summary>Gets how far away the sound can be heard, in sectors from 0 to 255.</summary>
    public int Range { get; init; } = 10;

    /// <summary>Gets how likely the sound is played when it is triggered, in percent from 0 to 100. The engines take 0 as 100, so it does not silence a sound.</summary>
    public int Chance { get; init; } = 100;

    /// <summary>Gets a value indicating whether the volume varies a little each time.</summary>
    public bool RandomVolume { get; init; }

    /// <summary>Gets a value indicating whether the pitch varies a little each time.</summary>
    public bool RandomPitch { get; init; }

    /// <summary>Gets a value indicating whether the sound is heard without a direction in the level.</summary>
    public bool DisablePanning { get; init; }

    /// <summary>Gets a value indicating whether Tomb Editor always takes the sound into a level when it finds the sounds of the level by itself.</summary>
    public bool Global { get; init; }

    /// <summary>Gets a value indicating whether the sound goes into a <c>MAIN.SFX</c> file for TR2 or TR3.</summary>
    public bool Indexed { get; init; }

    /// <summary>Gets what happens when the sound is triggered while it plays.</summary>
    public SoundLoop Loop { get; init; }

    /// <summary>Gets the file names of the samples, such as <c>door.wav</c>. One of them is chosen at random each time.</summary>
    public IReadOnlyList<string> Samples { get; init; } = [];

    /// <inheritdoc />
    public bool Equals(CatalogSound? other)
        => other is not null
            && Id == other.Id
            && Name == other.Name
            && Volume == other.Volume
            && Pitch == other.Pitch
            && Range == other.Range
            && Chance == other.Chance
            && RandomVolume == other.RandomVolume
            && RandomPitch == other.RandomPitch
            && DisablePanning == other.DisablePanning
            && Global == other.Global
            && Indexed == other.Indexed
            && Loop == other.Loop
            && Samples.SequenceEqual(other.Samples);

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Id, Name, Volume, Pitch, Range, Chance, HashCode.Combine(Samples.Count, Global, Indexed, Loop));
}

/// <summary>
/// What happens when a sound is triggered while it plays. Later versions can add values.
/// </summary>
public enum SoundLoop
{
    /// <summary>It is played once more beside itself.</summary>
    None,

    /// <summary>Nothing happens until it has ended.</summary>
    OneShotWait,

    /// <summary>It starts again from the beginning.</summary>
    OneShotRewound,

    /// <summary>It plays over and over until the engine stops it.</summary>
    Looped
}
