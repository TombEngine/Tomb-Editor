#nullable enable

using System.Collections.Generic;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.WadConversion;

/// <summary>The sounds a compiled level holds, as both compilers choose them from the level's sound settings.</summary>
/// <param name="SoundIds">The ids of the selected sounds; for TR2 and TR3 (MAIN.SFX) without the sound infos that are not indexed.</param>
/// <param name="SoundInfos">The sound infos of the selected sounds, in the order of the level's sound map.</param>
internal sealed record SoundSelection(List<int> SoundIds, List<WadSoundInfo> SoundInfos)
{
    /// <summary>
    /// Chooses the sounds of a level: the selected sounds (for games with MAIN.SFX) or the selected sounds that are available, of the level's sound
    /// map. A sound of a MAIN.SFX game that is not indexed is left out with a warning.
    /// </summary>
    /// <param name="settings">The level settings.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static SoundSelection Of(LevelSettings settings, IProgressReporter progressReporter)
    {
        var soundInfos = new List<WadSoundInfo>();
        var soundIds = settings.GameVersion.UsesMainSfx() ? new List<int>(settings.SelectedSounds) : new List<int>(settings.SelectedAndAvailableSounds);

        foreach (var soundInfo in settings.GlobalSoundMap)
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
}
