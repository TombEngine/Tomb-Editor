#nullable enable

using SoundTool.Extensions;
using SoundTool.Undo;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Copies sounds for the extensions.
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
}
