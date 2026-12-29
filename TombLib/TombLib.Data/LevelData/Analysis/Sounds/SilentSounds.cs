#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Sounds;

/// <summary>
/// Finds the selected sounds that the compiler leaves out of the level, so the game is silent where they belong: sounds that no loaded sound catalog has, and sounds whose samples are all
/// missing. Engines that take the samples from <c>MAIN.SFX</c> have none to miss.
/// </summary>
public static class SilentSounds
{
    // The sounds that a problem names; a level without any samples would list its whole catalog.
    private const int MaxNamedSounds = 10;

    private static readonly FindingFormat s_unknown = new("Sounds.Unknown", "{0} selected sounds are left out of the level, because no loaded sound catalog has them: {1}.");
    private static readonly FindingFormat s_unknownOne = new("Sounds.UnknownOne", "The selected sound {0} is left out of the level, because no loaded sound catalog has it.") { Kind = "Sounds.Unknown" };
    private static readonly FindingFormat s_checkCatalogs = new("Sounds.CheckCatalogs", "Check the sound catalogs in the level settings.");
    private static readonly FindingFormat s_missing = new("Sounds.MissingSamples", "{0} of the {1} selected sounds are left out of the level, because none of their samples were found: {2}.");
    private static readonly FindingFormat s_missingOne = new("Sounds.MissingSamplesOne", "1 of the {0} selected sounds is left out of the level, because none of its samples were found: {1}.") { Kind = "Sounds.MissingSamples" };
    private static readonly FindingFormat s_checkFolders = new("Sounds.CheckFolders", "Check the sound sample folders in the level settings.");

    /// <summary>Finds the selected sounds of a level that are silent.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>At most one problem of each kind, each with what to do about it.</returns>
    public static IEnumerable<(FindingText Problem, FindingText Suggestion)> Of(LevelSettings settings)
    {
        if (settings.Engine.Sounds.HasMainSfx || settings.SelectedSounds.Count == 0)
            return [];

        List<WadSoundInfo> soundMap = settings.GlobalSoundMap;

        return new[] { UnknownSounds(settings, soundMap), MissingSamples(settings, soundMap) }.OfType<(FindingText, FindingText)>();
    }

    // A catalog that was moved or could not be read takes its sounds with it, but the level still selects them.
    private static (FindingText, FindingText)? UnknownSounds(LevelSettings settings, List<WadSoundInfo> soundMap)
    {
        var known = soundMap.Select(static sound => sound.Id).ToHashSet();
        List<int> unknown = [.. settings.SelectedSounds.Distinct().Where(id => !known.Contains(id)).Order()];

        if (unknown.Count == 0)
            return null;

        FindingText names = FindingText.List(unknown.Select(static id => "#" + id), MaxNamedSounds);

        return (unknown.Count == 1 ? s_unknownOne.With(names) : s_unknown.With(unknown.Count, names), s_checkCatalogs);
    }

    // A sound with no samples at all in its catalog is silent on purpose, so only sounds that name samples count.
    private static (FindingText, FindingText)? MissingSamples(LevelSettings settings, List<WadSoundInfo> soundMap)
    {
        var selected = settings.SelectedSounds.ToHashSet();
        var kept = settings.SelectedAndAvailableSounds.ToHashSet();
        List<WadSoundInfo> withSamples = [.. soundMap.Where(sound => selected.Contains(sound.Id) && sound.Samples.Count > 0)];
        List<WadSoundInfo> missing = [.. withSamples.Where(sound => !kept.Contains(sound.Id))];

        if (missing.Count == 0)
            return null;

        FindingText names = FindingText.List(missing.Select(static sound => "#" + sound.Id + " " + sound.Name), MaxNamedSounds);

        return (missing.Count == 1 ? s_missingOne.With(withSamples.Count, names) : s_missing.With(missing.Count, withSamples.Count, names), s_checkFolders);
    }
}
