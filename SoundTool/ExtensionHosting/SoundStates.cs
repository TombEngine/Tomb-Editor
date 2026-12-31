#nullable enable

using SoundTool.Extensions;
using SoundTool.Undo;
using System.Linq;
using TombLib.Wad;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Copies sounds between what the extensions see and what the program holds.
/// </summary>
internal static class SoundStates
{
    /// <summary>Makes the sound that the extensions see.</summary>
    /// <param name="state">The sound of the program.</param>
    /// <returns>A copy.</returns>
    public static CatalogSound ToCatalogSound(this SoundState state) => new(state.Id)
    {
        Name = state.Name,
        Volume = state.Volume,
        Pitch = state.PitchFactor,
        Range = state.RangeInSectors,
        Chance = state.Chance,
        RandomVolume = state.RandomizeVolume,
        RandomPitch = state.RandomizePitch,
        DisablePanning = state.DisablePanning,
        Global = state.Global,
        Indexed = state.Indexed,
        Loop = (SoundLoop)state.LoopBehaviour,
        Samples = [.. state.Samples]
    };

    /// <summary>Makes the sound that the program holds.</summary>
    /// <param name="sound">The sound of an extension.</param>
    /// <returns>A copy.</returns>
    public static SoundState ToState(this CatalogSound sound) => new(
        sound.Id,
        sound.Name,
        sound.Volume,
        sound.Pitch,
        sound.Range,
        sound.Chance,
        sound.RandomVolume,
        sound.RandomPitch,
        sound.DisablePanning,
        sound.Global,
        sound.Indexed,
        checked((WadSoundLoopBehaviour)sound.Loop),
        [.. sound.Samples]);
}
