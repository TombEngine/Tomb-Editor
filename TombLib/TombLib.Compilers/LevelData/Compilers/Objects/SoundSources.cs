#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>What both compilers read from the sound sources of a level before each writes them in the format of its engine.</summary>
internal static class SoundSources
{
    /// <summary>
    /// Gets the sound sources that the level file holds, in the order of the rooms and of the objects in a room: those whose sound the sound catalogs of
    /// the level have. A sound source without a sound is left out; one whose sound is missing is left out with a warning.
    /// </summary>
    /// <param name="rooms">The rooms in the order of the level file.</param>
    /// <param name="settings">The settings of the level, with its wads and sound catalogs.</param>
    /// <param name="reporter">Takes the warnings.</param>
    public static List<SoundSourceInstance> Collect(IEnumerable<Room> rooms, LevelSettings settings, IProgressReporter reporter)
    {
        var result = new List<SoundSourceInstance>();

        foreach (SoundSourceInstance instance in rooms.SelectMany(room => room.Objects.OfType<SoundSourceInstance>()))
        {
            if (instance.IsEmpty)
                continue;

            if (settings.WadTryGetSoundInfo(instance.SoundId) is null)
            {
                reporter.ReportWarn("Sound (" + instance.SoundNameToDisplay + ") for sound source in room '" + instance.Room + "' at '" + instance.Position + "' is missing.");
                continue;
            }

            result.Add(instance);
        }

        return result;
    }

    /// <summary>
    /// Gets the rooms of a flip room pair that a sound source plays in. One set to play automatically plays in the room it is placed in, or in both
    /// rooms when its room has no flip room.
    /// </summary>
    /// <param name="instance">The sound source.</param>
    public static SoundSourceRooms PlaysIn(SoundSourceInstance instance)
        => instance.PlayMode switch
        {
            SoundSourcePlayMode.Automatic when !instance.Room.Alternated => SoundSourceRooms.Both,
            SoundSourcePlayMode.Automatic => instance.Room.IsAlternate ? SoundSourceRooms.Alternate : SoundSourceRooms.Base,
            SoundSourcePlayMode.Always => SoundSourceRooms.Both,
            SoundSourcePlayMode.OnlyInBaseRoom => SoundSourceRooms.Base,
            SoundSourcePlayMode.OnlyInAlternateRoom => SoundSourceRooms.Alternate,
            _ => SoundSourceRooms.None
        };
}
