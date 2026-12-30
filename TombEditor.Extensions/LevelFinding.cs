using System.Collections.Generic;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// A problem that a check of the level found.
/// </summary>
/// <param name="Code">
/// What kind of problem it is, written like the name of a check (<see cref="LevelCheck.Name"/>). The user ignores all problems of one kind together, in a room or in the level, so give two kinds two codes, and do not
/// change a code in a later version.
/// </param>
/// <param name="Kind">How bad it is.</param>
/// <param name="Text">What is wrong, in one sentence. The list shows up to 300 characters.</param>
public sealed record LevelFinding(string Code, MessageKind Kind, string Text)
{
    /// <summary>Gets what the user can do about it, or <see langword="null"/>.</summary>
    public string? Suggestion { get; init; }

    /// <summary>Gets where it is, or <see langword="null"/> when it concerns the level as a whole. A double click in the list goes there.</summary>
    public FindingPlace? Place { get; init; }

    /// <summary>Gets the other places of the same problem, which the list shows below it.</summary>
    public IReadOnlyList<FindingPlace> OtherPlaces { get; init; } = [];
}

/// <summary>
/// A place in the level that a problem names.
/// </summary>
/// <param name="Room">The room.</param>
public sealed record FindingPlace(RoomId Room)
{
    /// <summary>Gets the sectors, or <see langword="null"/> for the whole room or for where the object is.</summary>
    public SectorArea? Sectors { get; init; }

    /// <summary>Gets the object, or <see langword="null"/>. The user goes to it rather than to the sectors.</summary>
    public ObjectId? Object { get; init; }

    /// <summary>Gets what is there, in a few words, or <see langword="null"/>. The list shows it when the problem has several places.</summary>
    public string? Text { get; init; }

    /// <summary>Names the place of an object.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The place.</returns>
    public static FindingPlace Of(LevelObject instance)
        => new(instance.Room) { Object = instance.Id, Sectors = instance.Area };

    /// <summary>Names a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector along X.</param>
    /// <param name="z">The sector along Z.</param>
    /// <returns>The place.</returns>
    public static FindingPlace Of(RoomId room, int x, int z)
        => new(room) { Sectors = new SectorArea(x, z, 1, 1) };
}
