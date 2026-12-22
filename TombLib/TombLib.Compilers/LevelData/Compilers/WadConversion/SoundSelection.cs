#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.WadConversion;

/// <summary>The sounds a compiled level holds, as both compilers choose them from the level's sound settings.</summary>
/// <param name="SoundIds">The ids of the selected sounds; for TR2 and TR3 (MAIN.SFX) without the sound infos that are not indexed.</param>
/// <param name="SoundInfos">The sound infos of the selected sounds, in the order of the level's sound map.</param>
internal sealed record SoundSelection(List<int> SoundIds, List<WadSoundInfo> SoundInfos)
{
    // The sounds without samples that the warning names; a level without any samples would list its whole catalog.
    private const int MaxNamedSounds = 10;

    /// <summary>
    /// Chooses the sounds of a level: the selected sounds (for games with MAIN.SFX) or the selected sounds that are available, of the level's sound
    /// map. A sound of a MAIN.SFX game that is not indexed is left out with a warning, and so are the sounds of the other games whose samples are all missing.
    /// </summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static SoundSelection Of(LevelSettings settings, IProgressReporter progressReporter)
    {
        var soundInfos = new List<WadSoundInfo>();
        var soundIds = settings.GameVersion.UsesMainSfx() ? new List<int>(settings.SelectedSounds) : new List<int>(settings.SelectedAndAvailableSounds);
        var soundMap = settings.GlobalSoundMap;

        if (!settings.GameVersion.UsesMainSfx())
            WarnOfMissingSamples(settings, soundMap, soundIds, progressReporter);

        foreach (var soundInfo in soundMap)
        {
            if (!soundIds.Contains(soundInfo.Id))
                continue;

            if (settings.GameVersion.UsesMainSfx() && !soundInfo.Indexed)
            {
                progressReporter.ReportWarn("Sound info #" + soundInfo.Id +
                    " was selected but was not set as included for TR2-3 MAIN.SFX in SoundTool. It was removed.");
                soundIds.Remove(soundInfo.Id);
            }
            else
            {
                soundInfos.Add(soundInfo);
            }
        }

        return new SoundSelection(soundIds, soundInfos);
    }

    // A sound with no samples at all in its catalog is silent on purpose, so only sounds that name samples count.
    private static void WarnOfMissingSamples(LevelSettings settings, List<WadSoundInfo> soundMap, List<int> available, IProgressReporter progressReporter)
    {
        var selected = settings.SelectedSounds.ToHashSet();
        var kept = available.ToHashSet();
        List<WadSoundInfo> withSamples = [.. soundMap.Where(sound => selected.Contains(sound.Id) && sound.Samples.Count > 0)];
        List<WadSoundInfo> missing = [.. withSamples.Where(sound => !kept.Contains(sound.Id))];

        if (missing.Count == 0)
            return;

        string names = string.Join(", ", missing.Take(MaxNamedSounds).Select(static sound => "#" + sound.Id + " " + sound.Name));

        if (missing.Count > MaxNamedSounds)
            names += " and " + (missing.Count - MaxNamedSounds) + " more";

        progressReporter.ReportWarn(missing.Count + " of the " + withSamples.Count + " selected sounds are left out of the level, because none of their samples were found: " + names +
            ". Check the sound sample folders in the level settings.");
    }
}
