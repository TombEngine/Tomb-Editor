#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>
/// The sound preview of the animation editor: at each frame of the playback it plays the sounds that the anim commands of the animation play there under the chosen condition,
/// from the sound catalog of the reference level. A footstep effect plays a material sound, which changes every few seconds of playback.
/// </summary>
public sealed class AnimationSoundPreview
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    // Ticks of the playback between two changes of the material sound.
    private const int MaterialSwitchInterval = 30 * 3;

    private int _ticksSinceMaterialSwitch = MaterialSwitchInterval;
    private int _materialSoundId;

    /// <summary>Tells whether a sound can play in quicksand or under water in a game version, so that the preview offers these conditions.</summary>
    /// <param name="gameVersion">The game version of the wad.</param>
    /// <returns><see langword="true"/> when the engine has these conditions.</returns>
    public static bool HasLiquidConditions(TRVersion.Game gameVersion)
        => EngineSpec.OfOrUnknown(gameVersion).Wads.SoundConditions.Contains(WadSoundEnvironmentType.Quicksand);

    /// <summary>Gets the condition that follows <paramref name="condition"/> in the cycle of the condition button.</summary>
    /// <param name="condition">The current condition.</param>
    /// <param name="hasLiquidConditions">Whether the cycle has quicksand and underwater (<see cref="HasLiquidConditions"/>).</param>
    /// <returns>The next condition.</returns>
    public static SoundPreviewType Next(SoundPreviewType condition, bool hasLiquidConditions)
    {
        return condition switch
        {
            SoundPreviewType.Land => SoundPreviewType.LandWithMaterial,
            SoundPreviewType.LandWithMaterial => SoundPreviewType.Water,
            SoundPreviewType.Water => hasLiquidConditions ? SoundPreviewType.Quicksand : SoundPreviewType.Land,
            SoundPreviewType.Quicksand when hasLiquidConditions => SoundPreviewType.Underwater,
            _ => SoundPreviewType.Land
        };
    }

    /// <summary>
    /// Gets the sounds that the anim commands of an animation play at a frame under a condition, in the order of the commands: a sound command plays when its environment
    /// matches the condition, and a footstep effect (32 or 33) plays the material sound on land with material, from TR3 on.
    /// </summary>
    /// <param name="animation">The animation.</param>
    /// <param name="frame">The frame of the playback.</param>
    /// <param name="condition">The sound condition of the preview.</param>
    /// <param name="gameVersion">The game version of the wad.</param>
    /// <param name="materialSoundId">The id of the material sound that a footstep plays.</param>
    /// <returns>The ids of the sounds.</returns>
    public static IEnumerable<int> SoundsAt(WadAnimation animation, int frame, SoundPreviewType condition, TRVersion.Game gameVersion, int materialSoundId)
    {
        foreach (var command in animation.AnimCommands)
        {
            int id = -1;

            if (command.Type == WadAnimCommandType.PlaySound)
            {
                id = command.Parameter2;
            }
            else if (command.Type == WadAnimCommandType.FlipEffect && condition == SoundPreviewType.LandWithMaterial && EngineSpec.OfOrUnknown(gameVersion).Textures.HasFootStepSounds)
            {
                if (command.Parameter2 == 32 || command.Parameter2 == 33)
                    id = materialSoundId;
            }

            if (id == -1 || command.Parameter1 != frame)
                continue;

            var environment = command.Type == WadAnimCommandType.FlipEffect ? WadSoundEnvironmentType.Land : (WadSoundEnvironmentType)command.Parameter3;

            if (command.Type == WadAnimCommandType.FlipEffect &&
                (condition == SoundPreviewType.Water || condition == SoundPreviewType.Quicksand || condition == SoundPreviewType.Underwater))
            {
                continue;
            }

            if (environment == WadSoundEnvironmentType.Land && !(condition == SoundPreviewType.Land || condition == SoundPreviewType.LandWithMaterial))
                continue;

            if (environment == WadSoundEnvironmentType.Water && condition != SoundPreviewType.Water)
                continue;

            if (environment == WadSoundEnvironmentType.Quicksand && condition != SoundPreviewType.Quicksand)
                continue;

            if (environment == WadSoundEnvironmentType.Underwater && condition != SoundPreviewType.Underwater)
                continue;

            yield return id;
        }
    }

    /// <summary>
    /// Plays the sounds of a frame of the playback, which counts as one tick for the change of the material sound. A sound that the level does not have, or has not selected, or
    /// cannot play is reported instead.
    /// </summary>
    /// <param name="level">The reference level, whose sound catalog plays the sounds.</param>
    /// <param name="animation">The animation.</param>
    /// <param name="frame">The frame of the playback.</param>
    /// <param name="condition">The sound condition of the preview.</param>
    /// <param name="gameVersion">The game version of the wad.</param>
    /// <param name="warn">Shows a warning: the key of its localized text and the arguments of the text.</param>
    public void Play(Level level, WadAnimation animation, int frame, SoundPreviewType condition, TRVersion.Game gameVersion, Action<string, object[]> warn)
    {
        SwitchMaterial(level);

        foreach (int id in SoundsAt(animation, frame, condition, gameVersion, _materialSoundId))
        {
            var soundInfo = level.Settings.GlobalSoundMap.FirstOrDefault(sound => sound.Id == id);

            if (soundInfo is null)
            {
                warn("MsgSoundMissing", [id]);
                continue;
            }

            if (!level.Settings.SelectedSounds.Contains(id))
            {
                warn("MsgSoundDisabled", [id]);
                continue;
            }

            try
            {
                WadSoundPlayer.PlaySoundInfo(level, soundInfo);
            }
            catch (Exception exc)
            {
                s_logger.Warn(exc, "Unable to play sound info {Id}.", id);
                warn("MsgSoundPlayFailed", [id, exc.Message]);
            }
        }
    }

    // Every few seconds of playback a footstep takes another sound of the FOOTSTEPS_ sounds of the level.
    private void SwitchMaterial(Level level)
    {
        _ticksSinceMaterialSwitch++;

        if (_ticksSinceMaterialSwitch <= MaterialSwitchInterval)
            return;

        _ticksSinceMaterialSwitch = 0;

        var materialSounds = level.Settings.GlobalSoundMap.Where(sound => sound.Name.IndexOf("FOOTSTEPS_", StringComparison.InvariantCultureIgnoreCase) >= 0).ToList();

        if (materialSounds.Count <= 1)
            return;

        while (true)
        {
            var index = new Random().Next(0, materialSounds.Count - 1);

            if (index != _materialSoundId)
            {
                _materialSoundId = materialSounds[index].Id;
                break;
            }
        }
    }
}
