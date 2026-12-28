#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks that every room can be reached through portals from the room where Lara starts: rooms that no chain of portals that can be passed joins to her room.
/// </summary>
/// <remarks>
/// <para>
/// The chain goes through every portal that can be passed (all but those with solid faces), floor and ceiling portals included, so it tells whether a room is joined to the rest at all,
/// not whether Lara can walk, climb or jump into it: heights, walls and doors are not read. A flip room shares the portals of its room and is reached with it, so the check names base
/// rooms only. Without a placed Lara the check finds nothing; <see cref="LaraCheck"/> reports that.
/// </para>
/// <para>
/// A room can be cut off on purpose (a room for flyby cameras, a store of objects that triggers move), so a finding is a warning.
/// </para>
/// </remarks>
public sealed class ReachabilityCheck : ILevelCheck
{
    private static readonly FindingFormat s_solidOnly = new("Reachability.SolidOnly", "The way to this room from the room '{0}', where Lara starts, is through portals with solid faces only.");
    private static readonly FindingFormat s_none = new("Reachability.None", "No chain of portals leads to this room from the room '{0}', where Lara starts.");
    private static readonly FindingFormat s_connect = new("Reachability.Connect", "Connect the room with a portal, or leave it if Lara is not meant to get there, as a room for flyby cameras or a store of objects.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "reachability";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Reachability.Name", "Rooms without a way in");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Reachability.Description",
        "Looks for rooms that no chain of portals joins to the room where Lara starts.");

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        Room? laraRoom = LaraStart.Of(level)?.Room;

        if (laraRoom is null)
            return [];

        Room start = laraRoom.AlternateBaseRoom ?? laraRoom;
        HashSet<Room> passable = RoomConnections.JoinedTo(start, passableOnly: true);
        HashSet<Room> any = RoomConnections.JoinedTo(start, passableOnly: false);

        return [.. level.ExistingRooms.Where(room => room.AlternateBaseRoom is null && !passable.Contains(room)).Select(room => new LevelFinding(
            CheckId,
            LevelFindingSeverity.Warning,
            room,
            null,
            (any.Contains(room) ? s_solidOnly : s_none).With(start.Name),
            s_connect))];
    }
}
