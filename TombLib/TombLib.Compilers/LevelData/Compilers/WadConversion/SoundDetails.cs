#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.WadConversion;

/// <summary>The sound map and the sound detail records both compilers write for the chosen sound infos.</summary>
internal static class SoundDetails
{
    /// <summary>
    /// Maps each sound id to the index of its sound info, -1 where a sound id has none. A sound info whose id does not fit the map is left out with a
    /// warning.
    /// </summary>
    /// <param name="soundInfos">The chosen sound infos, in the order the file stores them.</param>
    /// <param name="mapSize">The number of sound ids the map holds.</param>
    /// <param name="progressReporter">Takes the warnings.</param>
    public static short[] MapOf(List<WadSoundInfo> soundInfos, int mapSize, IProgressReporter progressReporter)
    {
        var map = Enumerable.Repeat((short)-1, mapSize).ToArray<short>();

        foreach (var sound in soundInfos)
        {
            if (sound.Id >= mapSize)
            {
                progressReporter.ReportWarn("Sound info #" + sound.Id + " wasn't included because max. ID for this game version is " + mapSize + ".");
                continue;
            }

            map[sound.Id] = (short)soundInfos.IndexOf(sound);
        }

        return map;
    }

    /// <summary>The characteristics word of a sound info: loop behaviour, sample count and the panning, pitch and volume flags.</summary>
    /// <param name="soundInfo">The sound info.</param>
    /// <param name="tr1LoopCodes">Whether the loop behaviour takes the codes of TR1, which orders them differently.</param>
    public static ushort CharacteristicsOf(WadSoundInfo soundInfo, bool tr1LoopCodes)
    {
        ushort characteristics;

        if (tr1LoopCodes)
        {
            switch (soundInfo.LoopBehaviour)
            {
                default:
                case WadSoundLoopBehaviour.None:
                case WadSoundLoopBehaviour.OneShotRewound:
                    characteristics = 1;
                    break;
                case WadSoundLoopBehaviour.OneShotWait:
                    characteristics = 0;
                    break;
                case WadSoundLoopBehaviour.Looped:
                    characteristics = 2;
                    break;
            }
        }
        else
        {
            characteristics = (ushort)(3 & (int)soundInfo.LoopBehaviour);
        }

        characteristics |= (ushort)(soundInfo.Samples.Count << 2);
        if (soundInfo.DisablePanning)
            characteristics |= 0x1000;
        if (soundInfo.RandomizePitch)
            characteristics |= 0x2000;
        if (soundInfo.RandomizeVolume)
            characteristics |= 0x4000;

        return characteristics;
    }

    /// <summary>The sound detail record of TR3 and later (also TombEngine) for a sound info, without its first sample index.</summary>
    /// <param name="soundInfo">The sound info.</param>
    /// <param name="tr1LoopCodes">Whether the loop behaviour takes the codes of TR1.</param>
    public static tr3_sound_details Tr3Of(WadSoundInfo soundInfo, bool tr1LoopCodes)
    {
        var newSoundDetail = new tr3_sound_details();
        newSoundDetail.Volume = (byte)Math.Round(soundInfo.Volume / WadSoundInfo.MaxAttribValue * byte.MaxValue);
        newSoundDetail.Chance = (byte)Math.Floor((soundInfo.Chance == WadSoundInfo.MaxAttribValue ? 0 : soundInfo.Chance) / WadSoundInfo.MaxAttribValue * byte.MaxValue);
        newSoundDetail.Range = (byte)soundInfo.RangeInSectors;
        newSoundDetail.Pitch = (byte)Math.Round(soundInfo.PitchFactor / WadSoundInfo.MaxAttribValue * sbyte.MaxValue + (soundInfo.PitchFactor < 0 ? (byte.MaxValue + 1) : 0));
        newSoundDetail.Characteristics = CharacteristicsOf(soundInfo, tr1LoopCodes);
        return newSoundDetail;
    }
}
