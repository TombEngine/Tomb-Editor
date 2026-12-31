using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Counts for each room how much of it Lara gets to. A room and its flip room count together: a place that both have counts once.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
/// <param name="places">Copies the places.</param>
internal sealed class WalkthroughRooms(LevelIds ids, LaraWayValues places)
{
    /// <summary>Counts the rooms.</summary>
    /// <param name="start">The level as it is at the start, with the flip maps that are on.</param>
    /// <param name="verdict">What was found out about the level.</param>
    /// <param name="reached">The places that she gets to, each once.</param>
    /// <returns>The rooms that have places in one of their versions, in the order of the level, each in the version that is there at the start.</returns>
    public IReadOnlyList<WalkthroughRoom> Count(LevelSpace start, PlayabilityVerdict verdict, IReadOnlyList<ReachedPlace> reached)
    {
        Room[] flipRooms = [.. start.Level.ExistingRooms.Where(static room => room.AlternateBaseRoom is not null)];
        Dictionary<RoomId, RoomId> baseRooms = flipRooms.ToDictionary(ids.GetId, room => ids.GetId(LevelSpace.BaseOf(room)));
        PlayabilityReport report = verdict.Report;

        // The report has only the versions that came up.
        ILookup<RoomId, LevelPlace> all = report.Places.Concat(FindPlaces(start.Level, flipRooms)).Select(cell => InBaseRoom(places.Read(cell))).Distinct().ToLookup(static place => place.Room);
        ILookup<RoomId, ReachedPlace> got = reached.Select(at => at with { Place = InBaseRoom(at.Place) }).GroupBy(static at => at.Place, static (_, versions) => versions.MinBy(static at => at.Step))
            .ToLookup(static at => at.Place.Room);

        HashSet<Room> joined = RoomConnections.JoinedTo(LevelSpace.BaseOf(report.Start!.Value.Room), passableOnly: true);

        return [.. start.Rooms.Select(room => (Room: room, Base: ids.GetId(LevelSpace.BaseOf(room)))).Where(room => all.Contains(room.Base)).Select(room => new WalkthroughRoom(ids.GetId(room.Room))
        {
            PlaceCount = all[room.Base].Count(),
            ReachedCount = got[room.Base].Count(),
            Step = got[room.Base].Min(static at => (int?)at.Step),
            IsJoined = joined.Contains(LevelSpace.BaseOf(room.Room)),
            IsDoubtful = verdict.Doubtful.Contains(room.Room)
        })];

        LevelPlace InBaseRoom(LevelPlace place)
            => baseRooms.TryGetValue(place.Room, out RoomId room) ? place with { Room = room } : place;
    }

    // Both versions of the rooms that turn, whether she turns them or not.
    private static IEnumerable<RoomCell> FindPlaces(Level level, Room[] flipRooms)
    {
        if (flipRooms.Length == 0)
            return [];

        var unturned = new LevelSpace(level);
        var turned = new LevelSpace(level, flipRooms.Select(static room => (int)room.AlternateGroup).ToHashSet());

        return flipRooms.SelectMany(room => FindPlaces(unturned, LevelSpace.BaseOf(room)).Concat(FindPlaces(turned, room)));
    }

    // The sectors where one can stand or swim. Those where she falls on are none.
    private static IEnumerable<RoomCell> FindPlaces(LevelSpace space, Room room)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                var cell = new RoomCell(room, x, z);

                if (room.Sectors[x, z] is { WallPortal: null, IsFullWall: false } && space.Settle(cell) == cell)
                    yield return cell;
            }
        }
    }
}
