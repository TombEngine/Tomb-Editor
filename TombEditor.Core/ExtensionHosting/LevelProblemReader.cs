using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.LevelProblems;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using AddedFinding = TombEditor.Extensions.LevelFinding;
using LevelFinding = TombLib.LevelData.Analysis.Checks.LevelFinding;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies the list of the problems of a level into the records of the extensions.
/// </summary>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="texts">Writes the texts in the language of the user, or <see langword="null"/> to leave them English.</param>
public sealed class LevelProblemReader(LevelIds ids, IFindingTexts? texts = null)
{
    /// <summary>
    /// Reads the list, on the UI thread.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="revision">The revision of the level that was checked.</param>
    /// <returns>The problems, or <see langword="null"/> when the level was not checked yet.</returns>
    public LevelCheckResult? Read(ILevelProblemList list, long revision)
    {
        if (list.Findings is not { } findings)
            return null;

        Dictionary<string, LevelCheckEntry> checks = list.Checks.ToDictionary(static check => check.Id);

        return new LevelCheckResult(revision, [.. findings.Select(finding => Read(finding, checks.GetValueOrDefault(finding.Check), list.FindIgnored(finding)))])
        {
            FailedChecks = [.. findings.Where(LevelChecks.IsFailure).Select(static finding => finding.Check)],
            IsOutdated = list.IsOutdated
        };
    }

    /// <summary>Reads the checks that the next run makes, on the UI thread.</summary>
    /// <param name="list">The list.</param>
    /// <returns>The checks, in their order.</returns>
    public IReadOnlyList<LevelCheckInfo> ReadChecks(ILevelProblemList list)
        => [.. list.Checks.Select(check => new LevelCheckInfo(check.Id, Write(check.Name)) { Description = check.Description is null ? null : Write(check.Description), Extension = check.Extension })];

    /// <summary>Writes a text in the language of the user.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The words.</returns>
    public string Write(FindingText text)
        => texts?.Write(text) ?? text.ToString();

    private LevelProblem Read(LevelFinding finding, LevelCheckEntry? check, IgnoredFinding? ignored)
        => new(finding.Check, check is null ? finding.Check : Write(check.Name), Read(finding))
        {
            Extension = check?.Extension,
            IsIgnored = ignored is not null,
            Note = ignored is { Note.Length: > 0 } ? ignored.Note : null
        };

    private AddedFinding Read(LevelFinding finding)
    {
        List<FindingPlace> places = [];

        if (finding.Places.Count > 0)
            places.AddRange(finding.Places.Select(place => CreatePlace(place.Room ?? finding.Room, place.Sector, place.Area, place.Object, Write(place.Text))).OfType<FindingPlace>());
        else if (CreatePlace(finding.Room, finding.Sector, finding.Area, finding.Object, finding.PlaceText is { } text ? Write(text) : null) is { } only)
            places.Add(only);

        // The other rooms of a problem that no place names.
        places.AddRange(finding.OtherRooms.Select(ids.GetId).Except(places.Select(static place => place.Room)).Select(static room => new FindingPlace(room)));

        // An extension gets its own code back.
        string code = finding.Id ?? string.Empty;
        string own = finding.Check + "/";

        return new AddedFinding(code.StartsWith(own, StringComparison.Ordinal) ? code[own.Length..] : code, GetKind(finding.Severity), Write(finding.Message))
        {
            Suggestion = finding.Suggestion is null ? null : Write(finding.Suggestion),
            Place = places.FirstOrDefault(),
            OtherPlaces = [.. places.Skip(1)]
        };
    }

    private FindingPlace? CreatePlace(Room? room, VectorInt2? sector, RectangleInt2? area, ObjectInstance? instance, string? text)
    {
        if (room is null)
            return null;

        SectorArea? sectors = area is { } several ? LevelReader.GetArea(several) : sector is { } one ? new SectorArea(one.X, one.Y, 1, 1) : null;

        return new FindingPlace(ids.GetId(room)) { Sectors = sectors, Object = instance is null ? null : ids.GetId(instance), Text = text };
    }

    private static MessageKind GetKind(LevelFindingSeverity severity) => severity switch
    {
        LevelFindingSeverity.Error => MessageKind.Error,
        LevelFindingSeverity.Warning => MessageKind.Warning,
        _ => MessageKind.Information
    };
}
