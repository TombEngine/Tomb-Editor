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

    /// <summary>Finds the selected sounds of a level that are silent.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>At most one problem of each kind, each with what to do about it.</returns>
    public static IEnumerable<(string Problem, string Suggestion)> Of(LevelSettings settings)
    {
        if (settings.Engine.Sounds.HasMainSfx || settings.SelectedSounds.Count == 0)
            return [];

        List<WadSoundInfo> soundMap = settings.GlobalSoundMap;

        return new[] { UnknownSounds(settings, soundMap), MissingSamples(settings, soundMap) }.OfType<(string, string)>();
    }

    // A catalog that was moved or could not be read takes its sounds with it, but the level still selects them.
    private static (string, string)? UnknownSounds(LevelSettings settings, List<WadSoundInfo> soundMap)
    {
        var known = soundMap.Select(static sound => sound.Id).ToHashSet();
        List<int> unknown = [.. settings.SelectedSounds.Distinct().Where(id => !known.Contains(id)).Order()];

        if (unknown.Count == 0)
            return null;

        return (unknown.Count + " selected sounds are left out of the level, because no loaded sound catalog has them: " + FirstNames(unknown, static id => "#" + id) + ".",
            "Check the sound catalogs in the level settings.");
    }

    // A sound with no samples at all in its catalog is silent on purpose, so only sounds that name samples count.
    private static (string, string)? MissingSamples(LevelSettings settings, List<WadSoundInfo> soundMap)
    {
        var selected = settings.SelectedSounds.ToHashSet();
        var kept = settings.SelectedAndAvailableSounds.ToHashSet();
        List<WadSoundInfo> withSamples = [.. soundMap.Where(sound => selected.Contains(sound.Id) && sound.Samples.Count > 0)];
        List<WadSoundInfo> missing = [.. withSamples.Where(sound => !kept.Contains(sound.Id))];

        if (missing.Count == 0)
            return null;

        return (missing.Count + " of the " + withSamples.Count + " selected sounds are left out of the level, because none of their samples were found: "
            + FirstNames(missing, static sound => "#" + sound.Id + " " + sound.Name) + ".",
            "Check the sound sample folders in the level settings.");
    }

    private static string FirstNames<T>(IReadOnlyCollection<T> sounds, Func<T, string> name)
        => string.Join(", ", sounds.Take(MaxNamedSounds).Select(name)) + (sounds.Count > MaxNamedSounds ? " and " + (sounds.Count - MaxNamedSounds) + " more" : string.Empty);
}
