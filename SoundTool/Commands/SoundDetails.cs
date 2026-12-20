#nullable enable

using SoundTool.Undo;
using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Wad;

namespace SoundTool.Commands;

/// <summary>
/// One sound in full, as <c>sound.get</c> answers it and as the commands that change a sound answer with its new state.
/// </summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name of the sound.</param>
/// <param name="Volume">The volume, in percent of the full volume.</param>
/// <param name="Pitch">The pitch offset, in percent.</param>
/// <param name="Range">The distance at which the sound fades out, in sectors.</param>
/// <param name="Chance">The chance that the sound plays, in percent.</param>
/// <param name="RandomizeVolume">Whether the volume is lowered by a random amount each time the sound plays.</param>
/// <param name="RandomizePitch">Whether the pitch changes by a random amount each time the sound plays.</param>
/// <param name="DisablePanning">Whether the sound is not positioned in 3D.</param>
/// <param name="Global">Whether every level that uses the catalog gets the sound.</param>
/// <param name="Included">Whether the sound is included in a MAIN.SFX file.</param>
/// <param name="Mode">What the sound does when the game plays it again while it is playing.</param>
/// <param name="Samples">The file names of the samples, in order.</param>
/// <param name="Fingerprint">The fingerprint of the sound as it was read.</param>
public sealed record SoundDetails(
    [property: Description("The id of the sound: the number that the level and the scripts play it by.")] int Id,
    [property: Description("The name of the sound.")] string Name,
    [property: Description("The volume, in percent of the full volume (0 to 100).")] int Volume,
    [property: Description("The pitch offset, in percent (-100 to 100); 0 plays the samples at their own pitch.")] int Pitch,
    [property: Description("The distance at which the sound fades out, in sectors (one sector is 1024 units).")] int Range,
    [property: Description("The chance that the sound plays each time the game asks for it, in percent; 100 plays it every time.")] int Chance,
    [property: Description("Whether the volume is lowered by a random amount, up to an eighth of the full volume, each time the sound plays.")] bool RandomizeVolume,
    [property: Description("Whether the pitch is raised or lowered by a random amount each time the sound plays.")] bool RandomizePitch,
    [property: Description("Whether the sound is not positioned in 3D: it plays at the same volume from both speakers wherever its source is.")] bool DisablePanning,
    [property: Description("Whether every level that uses the catalog gets the sound, even when no object of the level plays it.")] bool Global,
    [property: Description("Whether the sound is included in a MAIN.SFX file built for TR2 or TR3.")] bool Included,
    [property: Description("What the sound does when the game plays it again while it is playing: none, oneShotWait, oneShotRewound or looped.")] WadSoundLoopBehaviour Mode,
    [property: Description("The file names of the samples, in order. The game picks one of them at random each time the sound plays.")] IReadOnlyList<string> Samples,
    [property: Description("The fingerprint of the sound as this answer read it: sixteen hexadecimal digits that change whenever a property or a sample of the sound changes.")] string Fingerprint)
{
    /// <summary>Describes a sound from its state.</summary>
    /// <param name="state">The state of the sound.</param>
    /// <returns>The details.</returns>
    public static SoundDetails From(SoundState state)
        => new(
            state.Id,
            state.Name,
            state.Volume,
            state.PitchFactor,
            state.RangeInSectors,
            state.Chance,
            state.RandomizeVolume,
            state.RandomizePitch,
            state.DisablePanning,
            state.Global,
            state.Indexed,
            state.LoopBehaviour,
            state.Samples,
            SoundFingerprint.Of(state));
}
