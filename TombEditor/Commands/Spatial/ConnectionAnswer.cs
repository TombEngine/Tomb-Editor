#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;

namespace TombEditor.Commands.Spatial;

/// <summary>One hop of a chain of rooms.</summary>
/// <param name="From">The room the hop leaves.</param>
/// <param name="To">The room the hop enters.</param>
/// <param name="Portals">The portals of the hop.</param>
public sealed record RoomHopInfo(
    [property: Description("The slot of the room the hop leaves.")] int From,
    [property: Description("The slot of the room the hop enters.")] int To,
    [property: Description("The portals of the room it leaves that lead to the room it enters, each with its address and sectors as portals.list gives them.")] IReadOnlyList<PortalEntry> Portals);

/// <summary>The answer of <c>space.connection</c>.</summary>
/// <param name="Connected">Whether Lara can pass from one room to the other.</param>
/// <param name="Direct">The portals between the two rooms.</param>
/// <param name="Route">The shortest chain of rooms through portals that can be passed.</param>
/// <param name="SolidRoute">The shortest chain through any portals, when there is no route.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record ConnectionAnswer(
    [property: Description("Whether a chain of portals that can be passed leads from the first room to the second. Doors, flip maps and the shape of the rooms are not considered: space.route answers whether Lara can walk it.")] bool Connected,
    [property: Description("The portals between the two rooms themselves: those of the first room, then those of the second; each says whether it can be passed (a portal with solid faces cannot).")] IReadOnlyList<PortalEntry> Direct,
    [property: Description("The shortest chain of rooms from the first to the second through portals that can be passed, hop by hop with the portals of each hop; null when there is none.")] IReadOnlyList<RoomHopInfo>? Route,
    [property: Description("When there is no route: the shortest chain through any portals, portals with solid faces included, so it shows which portal closes the way; otherwise null.")] IReadOnlyList<RoomHopInfo>? SolidRoute,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
