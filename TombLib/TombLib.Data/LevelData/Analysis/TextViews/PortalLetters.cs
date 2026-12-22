#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>
/// Gives each portal of a room the letter that marks it in the text views: A to Z, then a to z, in the order of the direction of the portal and then
/// of its lowest sector, so the letters do not depend on the order in which the portals were made.
/// </summary>
/// <remarks>
/// The letters that the grids use as symbols of their own are skipped, so a cell never means two things: F, J and L (diagonal walls on the plan grid), and
/// a, b, h and v (the heights and slopes of the floor and ceiling grids and their legend). A room has 45 letters; the portals beyond them share
/// <see cref="Overflow"/>.
/// </remarks>
internal sealed class PortalLetters
{
    /// <summary>The letters of the portals, in the order they are given.</summary>
    public const string Letters = "ABCDEGHIKMNOPQRSTUVWXYZcdefgijklmnopqrstuwxyz";

    /// <summary>The mark of the portals beyond the last letter.</summary>
    public const char Overflow = '?';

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

    /// <summary>Gets the portal of the room that a letter marks.</summary>
    /// <param name="letter">The letter.</param>
    /// <returns>The portal, or <see langword="null"/> when no portal of the room has the letter (<see cref="Overflow"/> marks no single portal).</returns>
    public PortalInstance? PortalOf(char letter)
    {
        int index = Letters.IndexOf(letter);

        return index >= 0 && index < _portals.Count ? _portals[index] : null;
    }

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
        string overflow = Overflow.ToString();
        IEnumerable<LegendEntry> lettered = portals.Where(portal => portal.Letter != overflow && used.Contains(portal.Letter)).Select(static portal => new LegendEntry(
            portal.Letter,
            $"portal {portal.Letter}, an opening in the {DescribeSide(portal.Direction)} into room {portal.Room}" + (portal.Traversable ? string.Empty : "; its faces are solid, so it cannot be passed")));

        return used.Contains(overflow)
            ? lettered.Append(new LegendEntry(overflow, $"a portal beyond the {Letters.Length} letters of a room; the list of the portals gives its sectors and where it leads"))
            : lettered;
    }

    /// <summary>Names the side of a room that a portal is on, as the legends write it.</summary>
    /// <param name="direction">The direction of the portal.</param>
    /// <returns>The side, for example <c>floor</c> or <c>north wall</c>.</returns>
    public static string DescribeSide(PortalDirection direction)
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
