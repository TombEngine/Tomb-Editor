#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Gives each portal of a room the letter that marks it in the text views: A to Z, then a to z, in the order of the direction of the portal and then
/// of its lowest sector, so the letters do not depend on the order in which the portals were made.
/// </summary>
internal sealed class PortalLetters
{
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const char Overflow = '?';

    private readonly Dictionary<PortalInstance, char> _letters = new(ReferenceEqualityComparer.Instance);
    private readonly List<PortalInstance> _portals;

    /// <summary>Initializes a new instance of the <see cref="PortalLetters"/> class with the portals of a room.</summary>
    /// <param name="room">The room.</param>
    public PortalLetters(Room room)
    {
        Room = room;
        _portals = [.. room.Portals.OrderBy(static portal => portal.Direction).ThenBy(static portal => portal.Area.X0).ThenBy(static portal => portal.Area.Y0)];

        for (int index = 0; index < _portals.Count; index++)
            _letters.Add(_portals[index], index < Letters.Length ? Letters[index] : Overflow);
    }

    /// <summary>Gets the room of the portals.</summary>
    public Room Room { get; }

    /// <summary>Gets the letter of a portal of the room.</summary>
    /// <param name="portal">The portal.</param>
    /// <returns>The letter.</returns>
    public char Of(PortalInstance portal)
        => _letters[portal];

    /// <summary>Describes the portals that cover a sector of an area, in the order of their letters.</summary>
    /// <param name="area">The area, in the sectors of the room.</param>
    /// <returns>The portals.</returns>
    public IReadOnlyList<MapPortal> Describe(RectangleInt2 area)
    {
        Room?[] rooms = Room.Level?.Rooms ?? [];

        return [.. _portals.Where(portal => portal.Area.Intersects(area)).Select(portal => new MapPortal(
            _letters[portal].ToString(),
            portal.Direction,
            Array.IndexOf(rooms, portal.AdjoiningRoom),
            portal.Area.X0,
            portal.Area.Y0,
            portal.Area.X1,
            portal.Area.Y1,
            portal.IsTraversable))];
    }

    /// <summary>Makes the legend entries of the portal letters that a grid uses.</summary>
    /// <param name="portals">The portals that the grid can show.</param>
    /// <param name="used">The symbols that the grid holds.</param>
    /// <returns>An entry for each letter that the grid holds, in the order of the letters.</returns>
    public static IEnumerable<LegendEntry> Legend(IReadOnlyList<MapPortal> portals, IReadOnlySet<string> used)
    {
        return portals.Where(portal => used.Contains(portal.Letter)).Select(static portal => new LegendEntry(
            portal.Letter,
            $"portal {portal.Letter}, an opening in the {DescribeSide(portal.Direction)} into room {portal.Room}" + (portal.Traversable ? string.Empty : "; its faces are solid, so it cannot be passed")));
    }

    private static string DescribeSide(PortalDirection direction)
    {
        return direction switch
        {
            PortalDirection.Floor => "floor",
            PortalDirection.Ceiling => "ceiling",
            PortalDirection.WallPositiveZ => "north wall",
            PortalDirection.WallNegativeZ => "south wall",
            PortalDirection.WallPositiveX => "east wall",
            _ => "west wall"
        };
    }
}
