#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>One problem that a level check found.</summary>
/// <param name="Check">The id of the check that found it, such as <see cref="ILevelCheck.Id"/>.</param>
/// <param name="Severity">How bad the problem is.</param>
/// <param name="Room">The room of the problem, or <see langword="null"/> when it concerns the level as a whole.</param>
/// <param name="Sector">The sector of the problem in <paramref name="Room"/> (X and Z in sectors from the corner of the room), or <see langword="null"/> when it concerns the whole room or the level.</param>
/// <param name="Message">What is wrong, in plain words.</param>
/// <param name="Suggestion">How to fix it, in plain words, or <see langword="null"/> when there is nothing to suggest.</param>
public sealed record LevelFinding(string Check, LevelFindingSeverity Severity, Room? Room, VectorInt2? Sector, FindingText Message, FindingText? Suggestion)
{
    private readonly string? _id;

    /// <summary>
    /// Gets the id of the kind of the problem, by which it can be ignored (<see cref="IgnoredFindings"/>), or <see langword="null"/> for a text without a format. It does not depend on how many places the problem has, and stays the
    /// same in every later version.
    /// </summary>
    public string? Id
    {
        get => _id ?? Message.Format?.Kind;
        init => _id = value;
    }

    /// <summary>Gets the object, the trigger or the portal of the problem, the first one of several, or <see langword="null"/> when the problem is none of an object.</summary>
    public ObjectInstance? Object { get; init; }

    /// <summary>Gets the sectors of the problem in <see cref="Room"/> when it is at more than one, or <see langword="null"/>. <see cref="Sector"/> is the first of them.</summary>
    public RectangleInt2? Area { get; init; }

    /// <summary>Gets what is at the place of a problem that has only one, in a few words, or <see langword="null"/>. A list does not show it.</summary>
    public FindingText? PlaceText { get; init; }

    /// <summary>Gets the places of a problem that is at several of them, in the order in which a list shows them, or an empty list. <see cref="Sector"/> is that of the first one.</summary>
    public IReadOnlyList<LevelFindingPlace> Places { get; init; } = [];

    /// <summary>Gets the other rooms of a problem that is in several of them, of which <see cref="Room"/> is the first, or an empty list.</summary>
    public IReadOnlyList<Room> OtherRooms { get; init; } = [];

    /// <summary>Gets every room of the problem: <see cref="Room"/> and <see cref="OtherRooms"/>, or an empty list when it concerns the level as a whole.</summary>
    public IEnumerable<Room> Rooms => Room is null ? [] : OtherRooms.Prepend(Room);
}
