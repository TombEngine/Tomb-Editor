#nullable enable

using System.ComponentModel;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>A portal of a room as the text views mark it: its letter, where it leads and the sectors it covers.</summary>
/// <param name="Letter">The letter that marks the portal in the grids.</param>
/// <param name="Direction">The side of the room that the portal is on.</param>
/// <param name="Room">The slot of the room that the portal leads to, or <c>-1</c> when that room is not in the room table.</param>
/// <param name="X0">The lowest X of the sectors of the portal.</param>
/// <param name="Z0">The lowest Z of the sectors of the portal.</param>
/// <param name="X1">The highest X of the sectors of the portal.</param>
/// <param name="Z1">The highest Z of the sectors of the portal.</param>
/// <param name="Traversable">Whether the player can pass the portal.</param>
public sealed record MapPortal(
    [property: Description("The letter that marks the portal in the grids: A to Z, then a to z, without F, J, L, a, b, h and v, which the grids use as symbols; ? for the portals of a room beyond the 45 letters.")] string Letter,
    [property: Description("The side of the room that the portal is on: floor (it opens down), ceiling (it opens up), or a wall: wallPositiveZ (north), wallNegativeZ (south), wallPositiveX (east) or wallNegativeX (west).")] PortalDirection Direction,
    [property: Description("The slot of the room that the portal leads to; -1 when that room is not in the level.")] int Room,
    [property: Description("The lowest x of the sectors of the portal, in the sectors of this room.")] int X0,
    [property: Description("The lowest z of the sectors of the portal.")] int Z0,
    [property: Description("The highest x of the sectors of the portal.")] int X1,
    [property: Description("The highest z of the sectors of the portal.")] int Z1,
    [property: Description("Whether the player can pass the portal; false when its faces are solid.")] bool Traversable);
