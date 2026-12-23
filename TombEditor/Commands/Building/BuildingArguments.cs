#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Building;

/// <summary>What opens a door that <c>build.door</c> places.</summary>
public enum DoorOpener
{
    /// <summary>Lara walking onto trigger sectors.</summary>
    Trigger,

    /// <summary>A switch on a wall that Lara pulls.</summary>
    Switch,

    /// <summary>A key hole (or a puzzle hole) on a wall that Lara uses an item on.</summary>
    Key
}

/// <summary>The arguments of <c>build.corridor</c>.</summary>
/// <param name="From">The slot of the first room.</param>
/// <param name="To">The slot of the second room.</param>
/// <param name="Width">The width of the corridor, in sectors.</param>
/// <param name="Height">The height of the corridor, in world units.</param>
/// <param name="Floor">The world height of the floor of the corridor, or <see langword="null"/> for the floor of the first room in front of it.</param>
/// <param name="At">Where the corridor starts across its way, in the sectors of the first room, or <see langword="null"/> for the middle.</param>
public sealed record CorridorArguments(
    [property: Description("The slot of the first room. Not a flip room: the portals reach the flip rooms by themselves.")] int From,
    [property: Description("The slot of the second room, which must face the first across a gap along X or Z (rooms that touch already take build.connect-rooms). Not a flip room.")] int To,
    [property: Description("The width of the corridor across its way, in sectors; default 1 (two metres).")] int Width = 1,
    [property: Description("The room between the floor and the ceiling of the corridor, in world units (256 per click); default 1024 (four clicks). Less than Lara's headroom (762 by default, rules.get gives the level's) makes a crawlspace, where the level is judged with crawling (rules.get moves.crawl).")] int Height = 1024,
    [property: Description("The world height of the flat floor of the corridor (Y up, 256 per click); without it the floor of the first room in front of the corridor. At each end the floor may differ from the room's by at most Lara's climb.")] int? Floor = null,
    [property: Description("The first sector of the corridor across its way, in the sector coordinates of the first room: its Z for a corridor along X, its X for one along Z. Without it the corridor is in the middle of where the rooms face each other.")] int? At = null);

/// <summary>The arguments of <c>build.connect-rooms</c>.</summary>
/// <param name="From">The slot of the first room.</param>
/// <param name="To">The slot of the second room.</param>
/// <param name="Area">The sectors of the first room that the portal may take, or <see langword="null"/> for all the sectors where the rooms touch.</param>
public sealed record ConnectRoomsArguments(
    [property: Description("The slot of the first room. Not a flip room: the portal reaches the flip rooms by itself.")] int From,
    [property: Description("The slot of the second room, which touches the first: side by side with their border walls overlapping, or one over the other. Not a flip room.")] int To,
    [property: Description("The sectors of the first room that the portal may take, in its coordinates; without it every sector where the rooms touch.")] SectorRect? Area = null);

/// <summary>The arguments of <c>build.door</c>.</summary>
/// <param name="Room">The slot of the room of the door.</param>
/// <param name="X">The sector of the door on X.</param>
/// <param name="Z">The sector of the door on Z.</param>
/// <param name="Blocks">The side of the sector that the door closes.</param>
/// <param name="ItemId">The id of the door moveable.</param>
/// <param name="Opener">What opens the door.</param>
/// <param name="TriggerArea">The trigger sectors, for <see cref="DoorOpener.Trigger"/>.</param>
/// <param name="OpenerRoom">The room of the switch, the key hole or the trigger sectors, or <see langword="null"/> for the room of the door.</param>
/// <param name="OpenerX">The sector of the switch or key hole on X.</param>
/// <param name="OpenerZ">The sector of the switch or key hole on Z.</param>
/// <param name="OpenerWall">The side of that sector where its wall is.</param>
/// <param name="OpenerItemId">The id of the switch or key hole moveable.</param>
/// <param name="OneShot">Whether the triggers work once only.</param>
public sealed record DoorArguments(
    [property: Description("The slot of the room of the door. Not a flip room.")] int Room,
    [property: Description("The sector of the door on X, in the room: open floor inside the border walls, usually just inside a doorway.")] int X,
    [property: Description("The sector of the door on Z, in the room.")] int Z,
    [property: Description("The side of the sector that the door closes: north (+Z), east (+X), south (-Z) or west (-X). While shut, the sector next to the door on that side is closed, and so is the room beyond when that sector is a wall portal. The door is turned to match.")] Heading Blocks,
    [property: Description("The id of the door moveable in the wads (placeables.list with category door lists them).")] int ItemId,
    [property: Description("What opens the door: trigger (Lara walks onto the trigger sectors), switch (a switch on a wall) or key (a key hole or puzzle hole on a wall).")] DoorOpener Opener,
    [property: Description("For the opener trigger: the sectors that open the door when Lara walks onto them, in the opener room; without it the sector of the door. Sectors without triggers.")] SectorRect? TriggerArea = null,
    [property: Description("The slot of the room of the switch, the key hole or the trigger sectors; without it the room of the door.")] int? OpenerRoom = null,
    [property: Description("For switch and key: the sector on X, in the opener room, where Lara stands to use it, in front of its wall.")] int? OpenerX = null,
    [property: Description("For switch and key: the sector on Z, in the opener room.")] int? OpenerZ = null,
    [property: Description("For switch and key: the side of that sector where the wall is: north, east, south or west. The object is turned to face the way Lara faces it.")] Heading? OpenerWall = null,
    [property: Description("For switch and key: the id of the switch, key hole or puzzle hole moveable in the wads.")] int? OpenerItemId = null,
    [property: Description("Whether the triggers work only once.")] bool OneShot = false);

/// <summary>The arguments of <c>build.stairs</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the stairs.</param>
/// <param name="Up">The direction in which the stairs rise.</param>
/// <param name="Rise">The height from the base to the top step.</param>
/// <param name="Base">The height that the stairs start from, or <see langword="null"/> for the floor before the first row.</param>
public sealed record StairsArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the stairs, in the room: open floor (no walls, floor portals, ghost blocks or diagonal steps) inside the border walls, at most 256 sectors. Each row across the way up is one step.")] SectorRect Area,
    [property: Description("The direction in which the stairs rise: north (+Z), east (+X), south (-Z) or west (-X).")] Heading Up,
    [property: Description("The height from the base to the top step, in world units (256 per click). It must divide into one equal step per row, each at most Lara's step (384 by default, rules.get gives the level's; one click in the classic engines, whose heights are whole clicks).")] int Rise,
    [property: Description("The floor height that the stairs start from, in world units relative to the y of the room as sectors.get gives heights; the first step is one step above it. Without it the floor just before the first row. A base below the floor of the area is refused when the new floor would reach into the space of a room below.")] int? Base = null);

/// <summary>The arguments of <c>build.slope</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the slope.</param>
/// <param name="Up">The direction in which the slope rises.</param>
/// <param name="Rise">The height from the low edge to the high edge.</param>
/// <param name="Slide">Whether Lara slides on the slope.</param>
/// <param name="Base">The height of the low edge, or <see langword="null"/> for the floor before the first row.</param>
public sealed record SlopeArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the slope, in the room: open floor inside the border walls, at most 256 sectors.")] SectorRect Area,
    [property: Description("The direction in which the slope rises: north (+Z), east (+X), south (-Z) or west (-X).")] Heading Up,
    [property: Description("The height from the low edge to the high edge of the area, in world units (256 per click), the same over every sector of the way.")] int Rise,
    [property: Description("Whether the slope is one that Lara slides down: more than two clicks (512) over a sector, in TombEngine 744 units (36 degrees) or more. Without it the slope must be walkable, so less than that.")] bool Slide = false,
    [property: Description("The height of the low edge, in world units relative to the y of the room; without it the floor just before the first row. A base below the floor of the area is refused when the new floor would reach into the space of a room below.")] int? Base = null);

/// <summary>The arguments of <c>build.pit</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the pit.</param>
/// <param name="Depth">How far the bottom is below the floor around the pit.</param>
/// <param name="Deadly">Whether the bottom kills Lara.</param>
/// <param name="Escapable">Whether Lara must be able to climb out.</param>
public sealed record PitArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the pit, in the room: open floor inside the border walls, at most 256 sectors.")] SectorRect Area,
    [property: Description("How far the flat bottom is below the floor around the pit (its lowest corner), in world units (256 per click).")] int Depth,
    [property: Description("Whether the bottom kills Lara (the death flag of its sectors).")] bool Deadly = false,
    [property: Description("Whether Lara must be able to climb out (a depth of at most her climb, seven clicks by default); the pit is refused when she could not.")] bool Escapable = false);

/// <summary>The arguments of <c>build.ledge</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors of the ledge.</param>
/// <param name="Height">How far the top is above the floor around the ledge.</param>
/// <param name="Reachable">Whether Lara must be able to climb onto the ledge from the floor around it.</param>
public sealed record LedgeArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors of the ledge, in the room: open floor inside the border walls, at most 256 sectors.")] SectorRect Area,
    [property: Description("How far the flat top is above the floor around the ledge (its lowest corner), in world units (256 per click).")] int Height,
    [property: Description("Whether Lara must be able to climb onto the ledge from the floor around it (at most her climb, seven clicks by default); default true. Pass false for a ledge she reaches from above or by a jump.")] bool Reachable = true);
