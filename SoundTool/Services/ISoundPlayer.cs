#nullable enable

using TombLib.LevelData;
using TombLib.Wad;

namespace SoundTool.Services;

/// <summary>Plays the preview of a sound through the samples of the reference project.</summary>
/// <remarks>The members throw when the sound cannot be played; a command of the kind Action lets that become a failed run, and no dialog opens.</remarks>
public interface ISoundPlayer
{
    /// <summary>Plays a sound.</summary>
    /// <param name="level">The reference project, which gives the sample paths.</param>
    /// <param name="sound">The sound.</param>
    void Play(Level level, WadSoundInfo sound);

    /// <summary>Stops every sample that plays.</summary>
    void Stop();
}
