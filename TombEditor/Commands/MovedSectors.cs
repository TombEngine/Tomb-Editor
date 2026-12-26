#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombEditor.Commands;

/// <summary>The sectors of one room whose heights an edit of other sectors moved.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Floor">The sectors whose floor moved, or <see langword="null"/> (then left out of the answer) when none did.</param>
/// <param name="Ceiling">The sectors whose ceiling moved, or <see langword="null"/> (then left out of the answer) when none did.</param>
/// <param name="WallParts">The walls whose lines between their parts moved, or <see langword="null"/> (then left out of the answer) when none did.</param>
public sealed record MovedSectors(
    [property: Description("The slot of the room, which can be the room of the command.")] int Room,
    [property: Description("The sectors whose floor moved, as rectangles in the coordinates of this room. Left out when none did.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SectorRect>? Floor,
    [property: Description("The sectors whose ceiling moved, as rectangles in the coordinates of this room. Left out when none did.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SectorRect>? Ceiling,
    [property: Description("The sectors where only the lines between the parts of a wall moved (the heights of a full wall, or the extra splits), as rectangles in the coordinates of this room. Left out when none did.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SectorRect>? WallParts);

/// <summary>
/// Finds what an edit moved beyond the sectors that it was given: a wall sector in the opening of a portal stands for the sector of the room behind it, and smoothing takes the corners around along,
/// also in other rooms. The user sees it in the 3D view, an agent only in the answer.
/// </summary>
/// <param name="level">The level.</param>
/// <param name="room">The room of the edit.</param>
/// <param name="region">The sectors that the edit was given.</param>
/// <param name="rooms">The rooms that the edit can change, before it runs.</param>
internal sealed class MovedSectorsFinder(Level level, Room room, SectorRegion region, IEnumerable<Room> rooms)
{
    private const int MaxListed = 8;

    private readonly List<(Room Room, RoomHeightsSnapshot Heights)> _before = [.. rooms.Select(static room => (room, new RoomHeightsSnapshot(room)))];

    /// <summary>Compares the rooms with what they were.</summary>
    /// <returns>The sectors that moved, without those that the edit was given, or <see langword="null"/> when no other sector moved.</returns>
    public IReadOnlyList<MovedSectors>? Find()
    {
        var moved = new List<MovedSectors>();

        foreach ((Room other, RoomHeightsSnapshot heights) in _before)
        {
            List<SectorHeightChange> changes = [.. heights.FindChanges().Where(change => other != room || !region.Contains(change.Position))];

            if (changes.Count > 0)
            {
                moved.Add(new MovedSectors(
                    RoomLookup.GetSlot(level, other),
                    Rectangles(changes, static change => change.Floor),
                    Rectangles(changes, static change => change.Ceiling),
                    Rectangles(changes, static change => change.WallParts)));
            }
        }

        return moved.Count > 0 ? [.. moved.OrderBy(static sectors => sectors.Room)] : null;
    }

    /// <summary>
    /// Says of which sectors of the edit nothing is to be seen in the room itself, because they are walls in the opening of a portal.
    /// </summary>
    /// <returns>The note, or <see langword="null"/> when the edit was given no such sector.</returns>
    public string? DescribeOpenings()
    {
        List<VectorInt2> openings = [.. region.SectorsWidened().Where(position => room.GetSectorTry(position)?.WallPortal is not null)];

        if (openings.Count == 0)
            return null;

        return $"The wall sectors {Name(openings)} are in the opening of a portal, where the floor and the ceiling are those of the room behind it (room {RoomsBehind(openings)}): the change moved them there, "
            + "see alsoMoved. To shape only this room, leave its wall sectors out.";
    }

    /// <summary>
    /// Says of which walls in the opening of a portal the edited split is not to be seen, because the sector behind the portal has the same one: the wall is drawn with that.
    /// </summary>
    /// <param name="part">The part that the edit moved.</param>
    /// <returns>The note, or <see langword="null"/> when there is no such wall.</returns>
    public string? DescribeCoveredSplits(SectorVerticalPart part)
    {
        if (!part.IsExtraSplit())
            return null;

        List<VectorInt2> covered = [.. region.SectorsWidened().Where(position => room.GetSectorTry(position)?.WallPortal is not null && room.GetSectorTryThroughPortal(position).Sector?.SplitExists(part) == true)];

        return covered.Count == 0
            ? null
            : $"The wall sectors {Name(covered)} are in the opening of a portal, and the sector behind it (room {RoomsBehind(covered)}) has this split too: the wall shows that one, so nothing of this change is to be seen. "
                + "Move the split of the sector behind.";
    }

    private static string Name(List<VectorInt2> positions)
    {
        string named = string.Join(", ", positions.Take(MaxListed).Select(static position => $"({position.X}, {position.Y})"));

        return positions.Count > MaxListed ? named + $" and {positions.Count - MaxListed} more" : named;
    }

    private string RoomsBehind(List<VectorInt2> openings)
        => string.Join(", ", openings.Select(position => RoomLookup.GetSlot(level, room.GetSectorTryThroughPortal(position).Room ?? room)).Distinct().Order());

    private static IReadOnlyList<SectorRect>? Rectangles(List<SectorHeightChange> changes, Func<SectorHeightChange, bool> isMoved)
    {
        SectorRegion moved = SectorRegion.FromRectangles(changes.Where(isMoved).Select(static change => new RectangleInt2(change.Position, change.Position)));

        return moved.IsEmpty ? null : [.. moved.ToRectangles().Select(SectorRect.From)];
    }
}
