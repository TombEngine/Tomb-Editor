using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using AddedFinding = TombEditor.Extensions.LevelFinding;
using LevelFinding = TombLib.LevelData.Analysis.Checks.LevelFinding;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What a level check of an extension found, once it was looked through: nothing in it can fail or go on later.
/// </summary>
internal sealed class FoundProblems
{
    /// <summary>The most characters of a text in the list.</summary>
    public const int MaxTextLength = 300;

    private const int MaxOtherPlaces = 1000;

    private readonly AddedFinding[] _items;
    private readonly int _leftOut;

    private FoundProblems(AddedFinding[] items, int leftOut)
    {
        _items = items;
        _leftOut = leftOut;
    }

    /// <summary>Gets what a check found that found nothing.</summary>
    public static FoundProblems None { get; } = new([], 0);

    /// <summary>
    /// Reads what a check returned.
    /// </summary>
    /// <param name="found">The findings.</param>
    /// <param name="maxItems">How many of them are listed; the rest is counted.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="InvalidOperationException">Something is missing that the list needs. The message is for the author of the check.</exception>
    public static FoundProblems Read(IReadOnlyList<AddedFinding>? found, int maxItems)
    {
        if (found is null)
            throw new InvalidOperationException("The check returned no list. It is an empty one when there are no problems.");

        AddedFinding[] items = [.. found.Take(maxItems).Select(Read)];

        return new FoundProblems(items, Math.Max(0, found.Count - maxItems));
    }

    /// <summary>
    /// Makes the findings for the list, on the UI thread. A room, an object or sectors that the level does not have are left out.
    /// </summary>
    /// <param name="checkId">The id of the check.</param>
    /// <param name="level">The level.</param>
    /// <param name="ids">Knows its rooms and objects.</param>
    /// <returns>The findings.</returns>
    public IReadOnlyList<LevelFinding> ToFindings(string checkId, Level level, LevelIds ids)
    {
        if (_items.Length == 0)
            return [];

        bool namesObjects = _items.Any(static item => item.Place?.Object is not null || item.OtherPlaces.Any(static place => place.Object is not null));
        Dictionary<RoomId, Room> rooms = level.ExistingRooms.ToDictionary(ids.GetId);
        Dictionary<ObjectId, ObjectInstance> objects = namesObjects ? level.ExistingRooms.SelectMany(static room => room.AnyObjects).DistinctBy(ids.GetId).ToDictionary(ids.GetId) : [];

        List<LevelFinding> findings = [.. _items.Select(item => ToFinding(checkId, item, place => Find(place, rooms, objects)))];

        if (_leftOut > 0)
            findings.Add(AddedCheckTexts.More(checkId, _leftOut));

        return findings;
    }

    private static AddedFinding Read(AddedFinding? item)
    {
        if (item is null)
            throw new InvalidOperationException("A finding is missing in the list of the check.");

        if (!AddedLevelChecks.IsName(item.Code))
            throw new InvalidOperationException($"The code of a finding is written like the name of a check, and this one is \"{item.Code}\".");

        if (string.IsNullOrWhiteSpace(item.Text))
            throw new InvalidOperationException($"A finding with the code \"{item.Code}\" has no text.");

        return item with
        {
            Text = SingleLineText.Fit(item.Text, MaxTextLength),
            Suggestion = string.IsNullOrWhiteSpace(item.Suggestion) ? null : SingleLineText.Fit(item.Suggestion, MaxTextLength),
            OtherPlaces = [.. (item.OtherPlaces ?? []).Where(static place => place is not null).Take(MaxOtherPlaces)]
        };
    }

    private static LevelFinding ToFinding(string checkId, AddedFinding item, Func<FindingPlace, LevelFindingPlace?> find)
    {
        (FindingPlace Given, LevelFindingPlace Found)[] pairs = [.. from given in item.Place is null ? item.OtherPlaces : item.OtherPlaces.Prepend(item.Place)
                                                                 let found = find(given)
                                                                 where found is not null
                                                                 select (given, found)];

        LevelFindingPlace[] places = [.. pairs.Select(static pair => pair.Found)];
        LevelFindingPlace? first = places.FirstOrDefault();

        return new LevelFinding(checkId, GetSeverity(item.Kind), first?.Room, first?.Sector, item.Text, item.Suggestion is { } suggestion ? (FindingText)suggestion : null)
        {
            Id = $"{checkId}/{item.Code}",
            Area = first?.Area,
            Object = first?.Object,
            PlaceText = pairs is [var only] && !string.IsNullOrWhiteSpace(only.Given.Text) ? only.Found.Text : null,
            Places = places.Length > 1 ? places : [],
            OtherRooms = [.. places.Select(static place => place.Room!).Distinct().Skip(1)]
        };
    }

    private static LevelFindingPlace? Find(FindingPlace place, Dictionary<RoomId, Room> rooms, Dictionary<ObjectId, ObjectInstance> objects)
    {
        ObjectInstance? instance = place.Object is { } id ? objects.GetValueOrDefault(id) : null;

        if ((instance?.Room ?? rooms.GetValueOrDefault(place.Room)) is not { } room)
            return null;

        RectangleInt2? area = (instance as SectorBasedObjectInstance)?.Area ?? GetArea(place.Sectors, room);

        string text = string.IsNullOrWhiteSpace(place.Text) ? instance?.ToShortString() ?? room.ToString() : place.Text;

        return new LevelFindingPlace(instance is PositionBasedObjectInstance placed ? placed.SectorPosition : area?.Start, SingleLineText.Fit(text, MaxTextLength))
        {
            Room = room,
            Area = area,
            Object = instance
        };
    }

    private static RectangleInt2? GetArea(SectorArea? area, Room room)
    {
        // The size comes first, because the sum with a huge one would be past the last number.
        return area is { X: >= 0, Z: >= 0, Width: >= 1, Length: >= 1 } sectors && sectors.Width <= room.NumXSectors && sectors.Length <= room.NumZSectors
            && sectors.X <= room.NumXSectors - sectors.Width && sectors.Z <= room.NumZSectors - sectors.Length
            ? new RectangleInt2(sectors.X, sectors.Z, sectors.X + sectors.Width - 1, sectors.Z + sectors.Length - 1)
            : null;
    }

    private static LevelFindingSeverity GetSeverity(MessageKind kind) => kind switch
    {
        MessageKind.Error => LevelFindingSeverity.Error,
        MessageKind.Information => LevelFindingSeverity.Information,
        _ => LevelFindingSeverity.Warning
    };
}
