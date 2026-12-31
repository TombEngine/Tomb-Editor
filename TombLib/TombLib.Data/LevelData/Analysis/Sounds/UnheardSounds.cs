#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Playability;
using TombLib.Wad;

namespace TombLib.LevelData.Analysis.Sounds;

/// <summary>
/// Finds sounds that the game is asked for and does not have: those that the animations of the placed moveables play and that the level does not select, and selected sounds that have no sample in their catalog.
/// </summary>
/// <remarks>
/// A level without any selected sound is left alone when the compiler picks the sounds (<see cref="LevelSettings.AutoAssignSoundsIfNoSelection"/>). What a script plays is not known here.
/// </remarks>
public static class UnheardSounds
{
    private const int MaxNamedSounds = 20;

    private static readonly FindingFormat s_notSelected = new("Sounds.NotSelected", "The animations of the placed objects play {0} sounds that the level does not select, so the game is silent there: {1}.");
    private static readonly FindingFormat s_notSelectedOne = new("Sounds.NotSelectedOne", "The animations of the placed objects play a sound that the level does not select, so the game is silent there: {0}.") { Kind = "Sounds.NotSelected" };
    private static readonly FindingFormat s_withoutSamples = new("Sounds.WithoutSamples", "{0} selected sounds have no sample in their sound catalog, so the game plays nothing for them: {1}.");
    private static readonly FindingFormat s_withoutSamplesOne = new("Sounds.WithoutSamplesOne", "The selected sound {0} has no sample in its sound catalog, so the game plays nothing for it.") { Kind = "Sounds.WithoutSamples" };

    /// <summary>Finds the sounds that the animations of placed moveables play, that a loaded catalog has with samples, and that the level does not select.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The problem, or <see langword="null"/>.</returns>
    public static FindingText? NotSelected(Level level)
    {
        LevelSettings settings = level.Settings;

        if (settings.SelectedSounds.Count == 0 && settings.AutoAssignSoundsIfNoSelection)
            return null;

        HashSet<int> selected = [.. settings.SelectedSounds];
        var players = new SortedDictionary<int, List<string>>();

        foreach (WadMoveableId id in level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>().Select(static moveable => moveable.WadObjectId).Distinct())
        {
            if (settings.WadTryGetMoveable(id) is not { } moveable)
                continue;

            foreach (int sound in UsedSounds.OfAnimations(moveable).Distinct().Where(sound => !selected.Contains(sound)))
            {
                if (!players.TryGetValue(sound, out List<string>? names))
                    players[sound] = names = [];

                names.Add(PlayRoles.SlotName(settings.GameVersion, id.TypeId));
            }
        }

        if (players.Count == 0)
            return null;

        // Selecting a sound that no catalog has, or that has no sample there, would change nothing.
        Dictionary<int, WadSoundInfo> known = settings.GlobalSoundMap.Where(static sound => sound.Samples.Count > 0).DistinctBy(static sound => sound.Id).ToDictionary(static sound => sound.Id);
        string[] missing = [.. players.Where(entry => known.ContainsKey(entry.Key)).Select(entry => $"#{entry.Key} {known[entry.Key].Name} ({string.Join(", ", entry.Value)})")];

        return missing.Length switch
        {
            0 => null,
            1 => s_notSelectedOne.With(missing[0]),
            _ => s_notSelected.With(missing.Length, FindingText.List(missing, MaxNamedSounds))
        };
    }

    /// <summary>Finds the selected sounds that have no sample in the catalog that the level takes them from.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The fact, or <see langword="null"/>.</returns>
    public static FindingText? WithoutSamples(LevelSettings settings)
    {
        HashSet<int> selected = [.. settings.SelectedSounds];
        string[] empty = [.. settings.GlobalSoundMap.Where(sound => selected.Contains(sound.Id) && sound.Samples.Count == 0).OrderBy(static sound => sound.Id).Select(static sound => $"#{sound.Id} {sound.Name}")];

        return empty.Length switch
        {
            0 => null,
            1 => s_withoutSamplesOne.With(empty[0]),
            _ => s_withoutSamples.With(empty.Length, FindingText.List(empty, MaxNamedSounds))
        };
    }
}
