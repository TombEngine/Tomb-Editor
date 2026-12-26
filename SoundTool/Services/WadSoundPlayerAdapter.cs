#nullable enable

using TombLib.LevelData;
using TombLib.Wad;

namespace SoundTool.Services;

/// <summary>Plays the preview with <see cref="WadSoundPlayer"/>.</summary>
public sealed class WadSoundPlayerAdapter : ISoundPlayer
{
    /// <inheritdoc />
    public void Play(Level level, WadSoundInfo sound)
        => WadSoundPlayer.PlaySoundInfo(level, sound);

    /// <inheritdoc />
    public void Stop()
        => WadSoundPlayer.StopSample();
}
