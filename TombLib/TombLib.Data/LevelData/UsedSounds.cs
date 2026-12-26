#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.LevelData
{
    /// <summary>
    /// Finds the sounds that a level uses and selects them in its settings, after those that are selected already. The settings may be a copy that is not in the level yet: the catalogs and the wads are those of the
    /// settings, the triggers and the sound sources those of the level.
    /// </summary>
    public static class UsedSounds
    {
        // The flip effects that play a fixed sound.
        private const ushort FloodEffect = 2;
        private const ushort LaraBubblesEffect = 3;
        private const ushort ExplosionEffect = 11;

        // The flip effects that play the sound that the timer of the trigger names. The two older ones of NG share the sounds: one plays those below 256 and one those from there on.
        private const ushort TimerFieldEffect = 10;
        private const ushort LowSoundEffect = 70;
        private const ushort HighSoundEffect = 71;
        private const ushort AnySoundEffect = 168;

        /// <summary>Selects every sound that can be found: what the engine needs, then what the wads, the triggers and the sound sources play.</summary>
        /// <param name="settings">The settings.</param>
        /// <param name="level">The level.</param>
        public static void AddDetected(LevelSettings settings, Level level)
        {
            AddNeededByEngine(settings);
            AddOfWads(settings);
            AddOfTriggers(settings, level);
            AddOfSoundSources(settings, level);
        }

        /// <summary>Selects the sounds that the engine plays by itself and those that a sound catalog marks as global.</summary>
        /// <param name="settings">The settings.</param>
        public static void AddNeededByEngine(LevelSettings settings)
        {
            Add(settings, TrCatalog.GetAllFixedByDefaultSounds(settings.GameVersion).Keys.Select(static id => (int)id));
            Add(settings, settings.SoundCatalogs.SelectMany(static catalog => catalog.Sounds?.SoundInfos ?? []).Where(static sound => sound.Global).Select(static sound => sound.Id));
        }

        /// <summary>Selects every sound of a catalog; a catalog that is not loaded has none.</summary>
        /// <param name="settings">The settings.</param>
        /// <param name="catalog">The catalog.</param>
        public static void AddOfCatalog(LevelSettings settings, ReferencedSoundCatalog catalog)
            => Add(settings, (catalog.Sounds?.SoundInfos ?? []).Select(static sound => sound.Id));

        /// <summary>Selects the sounds that the animations of the wads play.</summary>
        /// <param name="settings">The settings.</param>
        public static void AddOfWads(LevelSettings settings)
            => Add(settings, settings.Wads.SelectMany(static wad => wad.Wad?.Moveables.Values ?? []).SelectMany(OfAnimations));

        /// <summary>Lists the sounds that the animations of a moveable play.</summary>
        /// <param name="moveable">The moveable.</param>
        /// <returns>The ids of the sounds, one for each command that plays it.</returns>
        public static IEnumerable<int> OfAnimations(WadMoveable moveable)
            => moveable.Animations
                .SelectMany(static animation => animation.AnimCommands)
                .Where(static command => command.Type == WadAnimCommandType.PlaySound)
                .Select(static command => (int)command.Parameter2);

        /// <summary>Selects the sounds of the sound sources.</summary>
        /// <param name="settings">The settings.</param>
        /// <param name="level">The level.</param>
        public static void AddOfSoundSources(LevelSettings settings, Level level)
            => Add(settings, level.ExistingRooms.SelectMany(static room => room.Objects).OfType<SoundSourceInstance>().Where(static source => !source.IsEmpty).Select(static source => source.SoundId));

        /// <summary>Selects the sounds that the flip effects of the triggers play.</summary>
        /// <param name="settings">The settings, whose engine decides which flip effects play one.</param>
        /// <param name="level">The level.</param>
        public static void AddOfTriggers(LevelSettings settings, Level level)
            => Add(settings, level.ExistingRooms.SelectMany(static room => room.Triggers)
                .Where(static trigger => trigger.TargetType == TriggerTargetType.FlipEffect)
                .Select(trigger => FindSound(trigger, settings.Engine.Triggers.HasFloodSound))
                .OfType<int>());

        private static int? FindSound(TriggerInstance trigger, bool hasFloodSound)
            => (trigger.Target as TriggerParameterUshort)?.Key switch
            {
                FloodEffect => hasFloodSound ? 238 : null,
                LaraBubblesEffect => 37,
                ExplosionEffect => 105,
                TimerFieldEffect or LowSoundEffect or AnySoundEffect => ((TriggerParameterUshort)trigger.Timer).Key,
                HighSoundEffect => ((TriggerParameterUshort)trigger.Timer).Key + 256,
                _ => null
            };

        private static void Add(LevelSettings settings, IEnumerable<int> sounds)
        {
            foreach (int sound in sounds)
            {
                if (!settings.SelectedSounds.Contains(sound))
                    settings.SelectedSounds.Add(sound);
            }
        }
    }
}
