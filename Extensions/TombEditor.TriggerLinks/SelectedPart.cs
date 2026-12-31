using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Extensions;

namespace TombEditor.TriggerLinks;

/// <summary>
/// What the user has selected last: objects, or sectors with the triggers on them.
/// </summary>
/// <param name="Room">The selected room.</param>
/// <param name="Objects">The objects, or none when sectors were selected last.</param>
/// <param name="Sectors">The sectors, or none when objects were selected last.</param>
internal sealed record SelectedPart(RoomId Room, IReadOnlyList<ObjectId> Objects, IReadOnlyList<SectorArea> Sectors)
{
    /// <summary>
    /// Reads the selection.
    /// </summary>
    /// <param name="selection">The selection.</param>
    /// <returns>The part of it, or <see langword="null"/> when nothing is selected.</returns>
    public static SelectedPart? Read(ILevelSelection selection)
    {
        if (selection.Rooms is not [var room, ..])
            return null;

        return selection.LastSelected switch
        {
            LevelSelectionKind.Objects => new SelectedPart(room, selection.Objects, []),
            LevelSelectionKind.Sectors => new SelectedPart(room, [], selection.Sectors),
            _ => null
        };
    }

    /// <summary>
    /// Finds its links.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="settings">Which links the user wants to see.</param>
    /// <returns>The links. Several triggers of the same sectors have one link to an object.</returns>
    public IReadOnlyList<TriggerLink> FindLinks(LevelCopy level, LinkSettings settings)
    {
        IEnumerable<TriggerLink> links = Sectors.Count > 0
            ? level.Objects.Values.Where(IsOnSectors).SelectMany(trigger => level.Links.GetFrom(trigger.Id))
            : Objects.SelectMany(id => settings.OnlyFromTriggers ? level.Links.GetFrom(id) : level.Links.GetFrom(id).Concat(level.Links.GetTo(id)));

        if (settings.OnlyInRoom)
            links = links.Where(link => IsInRoom(link.From) && IsInRoom(link.To));

        return [.. links.DistinctBy(link => (GetPlace(level, link.From), link.To))];

        bool IsInRoom(ObjectId id)
            => level.Objects[id].Room == Room;
    }

    // Both versions of a room that flips are at the same place, often with the same triggers. A volume stands for itself.
    private static (Vector3 Room, SectorArea Area, ObjectId? Volume) GetPlace(LevelCopy level, ObjectId source)
        => level.Objects[source] is { Kind: LevelObjectKind.Trigger, Area: { } area, Room: var room } ? (level.Rooms.GetValueOrDefault(room), area, null) : (default, default, source);

    private bool IsOnSectors(LevelObject instance)
        => instance is { Kind: LevelObjectKind.Trigger, Area: { } area } && instance.Room == Room && Sectors.Any(sectors => IsTouching(sectors, area));

    private static bool IsTouching(SectorArea first, SectorArea second)
        => first.X < second.X + second.Width && second.X < first.X + first.Width && first.Z < second.Z + second.Length && second.Z < first.Z + first.Length;
}
