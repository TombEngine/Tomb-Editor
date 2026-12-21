#nullable enable

using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Wad;

namespace SoundTool.Commands;

/// <summary>The arguments of <c>file.open</c>.</summary>
/// <param name="Path">
/// The catalog to open, or <see langword="null"/> to ask the user with the file dialog. A recent file of the menu sends its path; the key and the
/// Open item send none.
/// </param>
public sealed record OpenCatalogArguments(string? Path = null);

/// <summary>The arguments of <c>sound.create</c>.</summary>
/// <param name="Id">The id of the new sound; it must not be negative or assigned already.</param>
/// <param name="Name">The name of the sound, or <see langword="null"/> for the default name of a new sound.</param>
/// <param name="SampleFiles">The full paths of the sample files of the sound, or <see langword="null"/> for none.</param>
public sealed record SoundCreateArguments(
    [property: Description("The id of the new sound: the number that the level and the scripts play it by. It must not be negative or assigned already.")] int Id,
    [property: Description("The name of the sound; without it the default name of a new sound (NEW_SOUND).")] string? Name = null,
    [property: Description("The full paths of .wav files that become the samples of the new sound, as sample.addFiles adds them: each sample is named by its file name, and a name given twice is added once. Without it the sound has no samples.")] IReadOnlyList<string>? SampleFiles = null);

/// <summary>The arguments of <c>sample.addFiles</c>.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Files">The full paths of the sample files.</param>
public sealed record AddSampleFilesArguments(
    [property: Description("The id of the sound that gets the samples.")] int Id,
    [property: Description("The full paths of the .wav files to add as samples of the sound, after the samples it has, in this order, as Browse adds the files that the user chooses. A sample is named by the file name of its file (the catalog keeps no folder), so a name that the sound has already, or that the list gives twice, is skipped. The game finds a sample in the sound folders of the level, so a file outside them is added but not found until it is copied there.")] IReadOnlyList<string> Files);

/// <summary>What <c>sample.addFiles</c> answers.</summary>
/// <param name="Sound">The sound after the command.</param>
/// <param name="Added">The samples that were added.</param>
/// <param name="Skipped">The samples that were skipped.</param>
/// <param name="NotInSampleFolders">The samples that the reference project does not find.</param>
public sealed record SampleFilesResult(
    [property: Description("The sound with its samples after the command, as sound.get answers it.")] SoundDetails Sound,
    [property: Description("The file names of the samples that were added, in order.")] IReadOnlyList<string> Added,
    [property: Description("The file names of the files that were not added because the sound has a sample of that name already (the names are compared without regard to case).")] IReadOnlyList<string> Skipped,
    [property: Description("The samples of the sound that the sound folders of the reference project do not hold, so neither the preview nor a level of that project finds them; copy the files into one of the folders that reference.open answered. Null while no reference project is loaded.")] IReadOnlyList<string>? NotInSampleFolders);

/// <summary>The arguments of <c>sound.select</c>.</summary>
/// <param name="Id">The id of the sound to select.</param>
public sealed record SoundSelectArguments(
    [property: Description("The id of the sound to select.")] int Id);

/// <summary>The arguments of the commands that read one sound: <c>sound.get</c>.</summary>
/// <param name="Id">The id of the sound.</param>
public sealed record SoundArguments(
    [property: Description("The id of the sound.")] int Id);

/// <summary>
/// The arguments of <c>sound.edit</c>: the sound and the properties to change. A property that is <see langword="null"/> keeps its value.
/// </summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The new name.</param>
/// <param name="Volume">The volume, in percent of the full volume, from 0 to 100.</param>
/// <param name="Pitch">The pitch offset, in percent, from -100 to 100; 0 plays the samples at their own pitch.</param>
/// <param name="Range">The distance at which the sound fades out, in sectors (1024 units), from 0 to 255.</param>
/// <param name="Chance">The chance that the sound plays when the game asks for it, in percent, from 0 to 100.</param>
/// <param name="RandomizeVolume">Whether the volume is lowered by a random amount each time the sound plays.</param>
/// <param name="RandomizePitch">Whether the pitch changes by a random amount each time the sound plays.</param>
/// <param name="DisablePanning">Whether the sound is not positioned in 3D.</param>
/// <param name="Global">Whether every level that uses the catalog gets the sound.</param>
/// <param name="Included">Whether the sound is included in a MAIN.SFX file.</param>
/// <param name="Mode">What the sound does when the game plays it again while it is playing.</param>
public sealed record SoundEditArguments(
    [property: Description("The id of the sound to change.")] int Id,
    [property: Description("The new name of the sound; it must not be blank.")] string? Name = null,
    [property: Description("The volume, in percent of the full volume, from 0 to 100.")] int? Volume = null,
    [property: Description("The pitch offset, in percent, from -100 (lowest) to 100 (highest); 0 plays the samples at their own pitch.")] int? Pitch = null,
    [property: Description("The distance at which the sound fades out, in sectors (one sector is 1024 units), from 0 to 255.")] int? Range = null,
    [property: Description("The chance that the sound plays each time the game asks for it, in percent, from 0 to 100; 100 plays it every time.")] int? Chance = null,
    [property: Description("Whether the volume is lowered by a random amount, up to an eighth of the full volume, each time the sound plays.")] bool? RandomizeVolume = null,
    [property: Description("Whether the pitch is raised or lowered by a random amount each time the sound plays.")] bool? RandomizePitch = null,
    [property: Description("Whether the sound is not positioned in 3D: it plays at the same volume from both speakers wherever its source is.")] bool? DisablePanning = null,
    [property: Description("Whether every level that uses the catalog gets the sound, even when no object of the level plays it.")] bool? Global = null,
    [property: Description("Whether the sound is included in a MAIN.SFX file built for TR2 or TR3.")] bool? Included = null,
    [property: Description("What the sound does when the game plays it again while it is playing: none (plays again in any case), oneShotWait (ignored while it plays), oneShotRewound (starts again from the beginning) or looped (loops until the game stops it).")] WadSoundLoopBehaviour? Mode = null)
{
    // The limits of the boxes of the window, which are the values that the compilers of the levels can store.
    private const int MaxPercent = 100;
    private const int MaxRange = 255;

    /// <summary>Makes the state that the sound has after the change: the given properties change and the others keep their value.</summary>
    /// <param name="state">The state of the sound now; its id is <see cref="Id"/>.</param>
    /// <returns>The new state.</returns>
    /// <exception cref="ArgumentException">The name is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A number is outside its range.</exception>
    public SoundState ApplyTo(SoundState state)
    {
        if (Name is not null && string.IsNullOrWhiteSpace(Name))
            throw new ArgumentException("The name of a sound must not be blank.", nameof(Name));

        return state with
        {
            Name = Name ?? state.Name,
            Volume = Check(Volume, 0, MaxPercent, nameof(Volume)) ?? state.Volume,
            PitchFactor = Check(Pitch, -MaxPercent, MaxPercent, nameof(Pitch)) ?? state.PitchFactor,
            RangeInSectors = Check(Range, 0, MaxRange, nameof(Range)) ?? state.RangeInSectors,
            Chance = Check(Chance, 0, MaxPercent, nameof(Chance)) ?? state.Chance,
            RandomizeVolume = RandomizeVolume ?? state.RandomizeVolume,
            RandomizePitch = RandomizePitch ?? state.RandomizePitch,
            DisablePanning = DisablePanning ?? state.DisablePanning,
            Global = Global ?? state.Global,
            Indexed = Included ?? state.Indexed,
            LoopBehaviour = Check(Mode) ?? state.LoopBehaviour
        };
    }

    private static int? Check(int? value, int minimum, int maximum, string name)
    {
        if (value is { } number && (number < minimum || number > maximum))
            throw new ArgumentOutOfRangeException(name, number, "The " + name.ToLowerInvariant() + " must be from " + minimum + " to " + maximum + ".");

        return value;
    }

    private static WadSoundLoopBehaviour? Check(WadSoundLoopBehaviour? mode)
    {
        if (mode is { } value && !Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(Mode), value, "The mode is none, oneShotWait, oneShotRewound or looped.");

        return mode;
    }
}

/// <summary>The arguments of <c>sound.setSamples</c>.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Samples">The file names of the samples, in the order that the sound gets; an empty list leaves the sound without samples.</param>
public sealed record SoundSamplesArguments(
    [property: Description("The id of the sound to change.")] int Id,
    [property: Description("The file names of the samples of the sound, in order, without a folder (for example door_open.wav; .wav is added to a name that does not end with it). They replace the samples that the sound has, so the list adds, removes and orders them. The game picks one of them at random each time the sound plays. An empty list leaves the sound without samples.")] IReadOnlyList<string> Samples);

/// <summary>The arguments of <c>sound.assignId</c>.</summary>
/// <param name="From">The id of the sound now.</param>
/// <param name="To">The id that the sound gets; it must not be negative or assigned already.</param>
public sealed record SoundAssignIdArguments(
    [property: Description("The id of the sound now.")] int From,
    [property: Description("The id that the sound gets. It must not be negative or assigned to another sound. The level and the scripts play the sound by this id.")] int To);

/// <summary>The arguments of <c>sound.remove</c>.</summary>
/// <param name="Ids">The ids of the sounds to remove.</param>
public sealed record SoundRemoveArguments(
    [property: Description("The ids of the sounds to remove from the catalog. Every id must name a sound, or nothing is removed.")] IReadOnlyList<int> Ids);

/// <summary>The arguments of <c>sound.setIncluded</c>.</summary>
/// <param name="Ids">The ids of the sounds.</param>
/// <param name="Included">Whether the sounds are included in a MAIN.SFX file.</param>
public sealed record SoundSetIncludedArguments(
    [property: Description("The ids of the sounds to change. Every id must name a sound, or nothing changes. The other sounds keep their value.")] IReadOnlyList<int> Ids,
    [property: Description("Whether the sounds are included in a MAIN.SFX file built for TR2 or TR3.")] bool Included);
