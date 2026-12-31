#nullable enable

using System;
using System.Linq;
using TombLib.Wad;

namespace SoundTool.Undo;

/// <summary>
/// Everything that the editor holds of one sound, as a value that compares by content: the unit of the undo snapshots of the catalog.
/// </summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name.</param>
/// <param name="Volume">The volume in percent.</param>
/// <param name="PitchFactor">The pitch in percent.</param>
/// <param name="RangeInSectors">The range in sectors.</param>
/// <param name="Chance">The chance in percent.</param>
/// <param name="RandomizeVolume">Whether the volume is randomized.</param>
/// <param name="RandomizePitch">Whether the pitch is randomized.</param>
/// <param name="DisablePanning">Whether the sound is not positioned in 3D.</param>
/// <param name="Global">Whether the sound is global.</param>
/// <param name="Indexed">Whether the sound is included for MAIN.SFX.</param>
/// <param name="LoopBehaviour">How the sound loops.</param>
/// <param name="Samples">The file names of the samples, in order.</param>
public sealed record SoundState(
    int Id,
    string Name,
    int Volume,
    int PitchFactor,
    int RangeInSectors,
    int Chance,
    bool RandomizeVolume,
    bool RandomizePitch,
    bool DisablePanning,
    bool Global,
    bool Indexed,
    WadSoundLoopBehaviour LoopBehaviour,
    string[] Samples)
{
    /// <inheritdoc />
    public bool Equals(SoundState? other)
    {
        return other is not null
            && Id == other.Id
            && Name == other.Name
            && Volume == other.Volume
            && PitchFactor == other.PitchFactor
            && RangeInSectors == other.RangeInSectors
            && Chance == other.Chance
            && RandomizeVolume == other.RandomizeVolume
            && RandomizePitch == other.RandomizePitch
            && DisablePanning == other.DisablePanning
            && Global == other.Global
            && Indexed == other.Indexed
            && LoopBehaviour == other.LoopBehaviour
            && Samples.AsSpan().SequenceEqual(other.Samples);
    }

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Id, Name, Volume, PitchFactor, RangeInSectors, Chance, HashCode.Combine(Samples.Length, Global, Indexed, LoopBehaviour));

    /// <summary>Makes the sound info that has this state.</summary>
    /// <returns>A new sound info.</returns>
    public WadSoundInfo ToSoundInfo()
        => new(Id)
        {
            Name = Name,
            Volume = Volume,
            PitchFactor = PitchFactor,
            RangeInSectors = RangeInSectors,
            Chance = Chance,
            RandomizeVolume = RandomizeVolume,
            RandomizePitch = RandomizePitch,
            DisablePanning = DisablePanning,
            Global = Global,
            Indexed = Indexed,
            LoopBehaviour = LoopBehaviour,
            Samples = [.. Samples.Select(sample => new WadSample(sample))]
        };
}
