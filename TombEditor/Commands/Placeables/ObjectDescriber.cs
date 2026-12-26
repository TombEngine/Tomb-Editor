#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands.Placeables;

/// <summary>Answers from the object handbook (<see cref="ObjectHandbook"/>) for the engine and the wads of a level.</summary>
public static class ObjectDescriber
{
    /// <summary>The most slots that one query describes.</summary>
    public const int MostSlots = 20;

    private const string StaticIsNoFloor = "no: a static mesh is no floor. Where Lara should stand, raise the sectors under it.";

    // These say no more than that Lara does not stand on the object, which nobody would try with a door or a flame.
    private static readonly HashSet<string> s_plainNo = new(StringComparer.Ordinal) { "no", "no, solid", "no, she passes through", "no, it cannot be seen" };

    /// <summary>Describes the slots or the objects that fit a wish; without either, lists what is described.</summary>
    /// <param name="settings">The settings of the level, with its wads.</param>
    /// <param name="arguments">The slots or the wish.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="CommandInvalidArgumentsException">Slots and a wish are given together, there are too many slots, or a slot is not one of the engine.</exception>
    public static PlaceableDescribeResult Describe(LevelSettings settings, PlaceableDescribeArguments arguments)
    {
        TRVersion.Game game = settings.GameVersion;
        ObjectHandbook.Chapter chapter = ObjectHandbook.Embedded.Of(game);
        bool hasSlots = arguments.Slots is { Count: > 0 };
        bool hasWish = !string.IsNullOrWhiteSpace(arguments.Wish);

        if (hasSlots && hasWish)
            throw new CommandInvalidArgumentsException("Give slots or a wish, not both.");

        var notes = new List<string>();
        IReadOnlyList<ObjectHandbookEntry> entries = [];
        PlaceableGroup[]? groups = null;

        if (hasSlots)
        {
            entries = EntriesOf(game, chapter, arguments.Slots!, notes);
        }
        else if (chapter.Entries.Count == 0)
        {
            notes.Add("No object is described for this engine. Ask the user what an object does, or try it in the game.");
        }
        else if (hasWish)
        {
            entries = ObjectSearch.Find(chapter.Entries, arguments.Wish!);

            if (entries.Count == 0)
                notes.Add("No description fits these words. Try another word, or call this without arguments for the list of the objects.");
        }
        else
        {
            groups = [.. chapter.Entries.GroupBy(static entry => entry.Group).Select(static group => new PlaceableGroup(group.Key, [.. group.Select(static entry => entry.Names)]))];
        }

        var result = new PlaceableDescribeResult(game, [.. entries.Select(entry => DescriptionOf(settings, entry))], notes, groups, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <summary>Says what a moveable is for, in a few words.</summary>
    /// <param name="game">The game version.</param>
    /// <param name="slot">The id of its slot.</param>
    /// <returns>The words, or <see langword="null"/> when the slot is not described for the engine.</returns>
    public static string? PurposeOf(TRVersion.Game game, uint slot)
        => ObjectHandbook.Embedded.Of(game).Find(slot)?.Purpose;

    /// <summary>Says what there is to know about an object that was just placed.</summary>
    /// <param name="game">The game version.</param>
    /// <param name="instance">The object.</param>
    /// <returns>The hint, or <see langword="null"/> when there is nothing to say.</returns>
    public static PlacedObjectHint? HintOf(TRVersion.Game game, ObjectInstance instance)
    {
        if (instance is StaticInstance)
            return new PlacedObjectHint(null, null, StaticIsNoFloor);

        if (instance is not MoveableInstance moveable)
            return null;

        ObjectHandbook.Chapter chapter = ObjectHandbook.Embedded.Of(game);
        uint slot = moveable.WadObjectId.TypeId;

        if (chapter.Find(slot) is { } entry)
            return new PlacedObjectHint(entry.Brings, entry.Needs, s_plainNo.Contains(entry.Stand) ? null : entry.Stand);

        return chapter.FindRemark(slot) is { } remark ? new PlacedObjectHint(null, remark, null) : null;
    }

    private static List<ObjectHandbookEntry> EntriesOf(TRVersion.Game game, ObjectHandbook.Chapter chapter, IReadOnlyList<string> slots, List<string> notes)
    {
        if (slots.Count > MostSlots)
            throw new CommandInvalidArgumentsException($"These are {slots.Count} slots; at most {MostSlots} are described at once.");

        var entries = new List<ObjectHandbookEntry>();

        foreach (string text in slots)
        {
            uint slot = SlotOf(game, text);

            if (chapter.Find(slot) is { } entry)
            {
                if (!entries.Contains(entry))
                    entries.Add(entry);
            }
            else
            {
                notes.Add($"{TrCatalog.GetMoveableName(game, slot)} ({slot}): {chapter.FindRemark(slot) ?? "not described for this engine. Do not guess: ask the user, or try it in the game."}");
            }
        }

        return entries;
    }

    private static uint SlotOf(TRVersion.Game game, string text)
    {
        string name = text.Trim();

        if (uint.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out uint id))
        {
            return TrCatalog.GetAllMoveables(game).ContainsKey(id)
                ? id
                : throw new CommandInvalidArgumentsException($"The engine of the level has no moveable slot {id}; placeables.list lists what the wads offer.");
        }

        return TrCatalog.GetItemIndex(game, name, out bool isMoveable) is { } slot && isMoveable
            ? slot
            : throw new CommandInvalidArgumentsException($"The engine of the level has no moveable slot named {name}; placeables.list lists the names, and a wish searches by words.");
    }

    private static PlaceableDescription DescriptionOf(LevelSettings settings, ObjectHandbookEntry entry)
    {
        uint[] inWads = [.. entry.Slots.Where(slot => settings.WadTryGetMoveable(new WadMoveableId(slot)) is not null)];

        return new PlaceableDescription(
            entry.Names,
            RangesOf(entry.Slots),
            inWads.Length == 0 ? null : RangesOf(inWads),
            entry.Purpose,
            entry.Brings,
            entry.Needs,
            entry.Ocb,
            entry.Place,
            entry.Stand);
    }

    // 5, 6, 7 and 9 are written as "5-7, 9".
    private static string RangesOf(IReadOnlyList<uint> slots)
    {
        var ranges = new List<string>();

        for (int first = 0; first < slots.Count;)
        {
            int last = first;

            while (last + 1 < slots.Count && slots[last + 1] == slots[last] + 1)
                last++;

            ranges.Add(first == last ? $"{slots[first]}" : $"{slots[first]}-{slots[last]}");
            first = last + 1;
        }

        return string.Join(", ", ranges);
    }
}
