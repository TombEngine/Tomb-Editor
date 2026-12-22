#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.Spatial;

/// <summary>A sector of a room, by the slot of the room and the coordinates of the sector in it.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector on X, in the room.</param>
/// <param name="Z">The sector on Z, in the room.</param>
public sealed record SectorAddress(
    [property: Description("The slot of the room. A flip room is not taken: the spatial queries read the level with every flip map off, so pass its base room.")] int Room,
    [property: Description("The sector on X, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int X,
    [property: Description("The sector on Z, in sectors from the corner of the room with the lowest X and Z (the border wall is 0).")] int Z);

/// <summary>A point of the world.</summary>
/// <param name="X">The world X.</param>
/// <param name="Y">The world height.</param>
/// <param name="Z">The world Z.</param>
public sealed record WorldPoint(
    [property: Description("The world X in world units (1024 per sector): (x of the room + sector + fraction of the sector) times 1024, with the room position from rooms.list.")] float X,
    [property: Description("The world height in world units, Y up (256 per click): the y of the room plus the height relative to the room that sectors.get gives.")] float Y,
    [property: Description("The world Z in world units (1024 per sector), counted like X.")] float Z);

/// <summary>The arguments of <c>space.connection</c>.</summary>
/// <param name="From">The slot of the first room.</param>
/// <param name="To">The slot of the second room.</param>
public sealed record ConnectionArguments(
    [property: Description("The slot of the first room. A flip room is not taken: the spatial queries read the level with every flip map off, so pass its base room.")] int From,
    [property: Description("The slot of the second room, not the first; a flip room is not taken either.")] int To);

/// <summary>The arguments of <c>space.route</c>.</summary>
/// <param name="From">The sector Lara starts in.</param>
/// <param name="To">The sector she should get to.</param>
public sealed record RouteArguments(
    [property: Description("The sector Lara starts in. A sector over a floor portal stands for the floor or water below it that she falls to.")] SectorAddress From,
    [property: Description("The sector she should get to, found the same way.")] SectorAddress To);

/// <summary>The arguments of <c>space.jump</c>.</summary>
/// <param name="From">The sector Lara takes off from.</param>
/// <param name="To">The sector she jumps to.</param>
public sealed record JumpArguments(
    [property: Description("The sector Lara takes off from: the last sector she runs on, at the edge of the gap.")] SectorAddress From,
    [property: Description("The sector she jumps to, in any room; the jump follows the straight line between the middles of the two sectors.")] SectorAddress To);

/// <summary>The arguments of <c>space.line-of-sight</c>.</summary>
/// <param name="From">The start of the line.</param>
/// <param name="To">The end of the line.</param>
public sealed record SightArguments(
    [property: Description("The start of the line, a world point in world units.")] WorldPoint From,
    [property: Description("The end of the line, a world point in world units.")] WorldPoint To);
