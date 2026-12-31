#nullable enable

using SoundTool.Extensions;
using SoundTool.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Checks an edit of the catalog and works out the sounds after it. It changes nothing.
/// </summary>
/// <param name="text">The texts of SoundTool.</param>
/// <remarks>The limits are those of the boxes of the main window. A sound of a file can be outside of them and keeps such a value until something changes it.</remarks>
internal sealed class SoundEditCheck(ILocalizationService text)
{
    /// <summary>
    /// Checks an edit.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="sounds">The sounds of the catalog.</param>
    /// <returns>The sounds after the edit.</returns>
    /// <exception cref="SoundEditRefusedException">A change is not possible.</exception>
    public SoundEditPlan Check(SoundEdit edit, IReadOnlyList<SoundState> sounds)
    {
        SoundState?[] kept = [.. sounds];
        var added = new List<SoundState>();

        // What the changes name, and the ids that they give away. Whether such an id is free shows only when all changes are known.
        var named = new HashSet<(int Index, Type Change)>();
        var given = new List<(int Change, int Id)>();

        // The changes of the ids come last, so the others find the sounds by the ids that they had.
        for (int change = 0; change < edit.Changes.Count; change++)
        {
            switch (edit.Changes[change])
            {
                case AddSound add:
                    added.Add(CheckValues(change, add.Sound.ToState(), present: null));
                    given.Add((change, add.Sound.Id));
                    break;

                case SetSound set:
                {
                    int index = Find(change, set.Sound.Id);
                    kept[index] = CheckValues(change, set.Sound.ToState(), sounds[index]);
                    break;
                }

                case ChangeSoundId renumber:
                    Find(change, renumber.Id);
                    given.Add((change, renumber.NewId));
                    break;

                case DeleteSound delete:
                    kept[Find(change, delete.Id)] = null;
                    break;

                default:
                    throw Refuse(change, "NoChange");
            }
        }

        foreach (ChangeSoundId renumber in edit.Changes.OfType<ChangeSoundId>())
        {
            int index = FindIndex(renumber.Id);
            kept[index] = kept[index]! with { Id = renumber.NewId };
        }

        ILookup<int, SoundState> after = kept.OfType<SoundState>().Concat(added).ToLookup(static sound => sound.Id);

        foreach ((int change, int id) in given)
        {
            if (id < 0)
                throw Refuse(change, "NegativeId");

            if (after[id].Skip(1).Any())
                throw Refuse(change, "IdTaken", id);
        }

        return new SoundEditPlan(kept, added);

        int Find(int change, int id)
        {
            int count = sounds.Count(sound => sound.Id == id);

            if (count != 1)
                throw Refuse(change, count == 0 ? "SoundGone" : "SoundUnclear", id);

            int index = FindIndex(id);
            Type kind = edit.Changes[change].GetType();

            // Only the values and the id of one sound can change together.
            bool isFree = kind == typeof(DeleteSound)
                ? !named.Any(other => other.Index == index)
                : !named.Contains((index, kind)) && !named.Contains((index, typeof(DeleteSound)));

            if (!isFree)
                throw Refuse(change, "SoundTwice", id);

            named.Add((index, kind));

            return index;
        }

        int FindIndex(int id)
            => sounds.Select(static (sound, index) => (sound.Id, Index: index)).First(pair => pair.Id == id).Index;
    }

    private SoundState CheckValues(int change, SoundState sound, SoundState? present)
    {
        CheckRange("VolumeRange", static state => state.Volume, 0, 100);
        CheckRange("PitchRange", static state => state.PitchFactor, -100, 100);
        CheckRange("RangeRange", static state => state.RangeInSectors, 0, 255);
        CheckRange("ChanceRange", static state => state.Chance, 0, 100);
        CheckRange("NoLoop", static state => (int)state.LoopBehaviour, (int)WadSoundLoopBehaviour.None, (int)WadSoundLoopBehaviour.Looped);

        if (sound.Name != present?.Name)
            CheckText(sound.Name);

        foreach (string sample in sound.Samples.Except(present?.Samples ?? []))
        {
            CheckText(sample);

            if (string.IsNullOrWhiteSpace(sample))
                throw Refuse(change, "SampleNameEmpty");
        }

        return sound;

        void CheckRange(string reason, Func<SoundState, int> read, int least, int most)
        {
            int value = read(sound);

            if ((value < least || value > most) && (present is null || value != read(present)))
                throw Refuse(change, reason, least, most);
        }

        // The XML file could not be read again with some of them.
        void CheckText(string value)
        {
            if (value.Any(char.IsControl) || !IsXmlText(value))
                throw Refuse(change, "WrongText");
        }
    }

    private static bool IsXmlText(string value)
    {
        try
        {
            XmlConvert.VerifyXmlChars(value);

            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private SoundEditRefusedException Refuse(int change, string reason, params object[] arguments)
        => new(change, text.Format("~SoundTool.SoundEdits." + reason, arguments));
}

/// <summary>
/// The sounds after an edit.
/// </summary>
/// <param name="Kept">The sounds of the catalog in their order, with <see langword="null"/> for a deleted one.</param>
/// <param name="Added">The new sounds.</param>
internal sealed record SoundEditPlan(IReadOnlyList<SoundState?> Kept, IReadOnlyList<SoundState> Added);
