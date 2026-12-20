#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Commands.Spatial;

/// <summary>The answer of <c>space.line-of-sight</c>.</summary>
/// <param name="Clear">Whether nothing blocks the line.</param>
/// <param name="Block">What blocks it first.</param>
/// <param name="BlockedAt">Where it is blocked.</param>
/// <param name="BlockedIn">The sector the line was in when it was blocked.</param>
/// <param name="Length">The length of the line.</param>
/// <param name="ClearLength">How far it runs before it is blocked.</param>
/// <param name="Rooms">The rooms it passes through.</param>
/// <param name="Fingerprint">The fingerprint of the values of the answer.</param>
public sealed record SightAnswer(
    [property: Description("Whether the straight line runs through open space only, through the rooms and their portals. Objects and imported geometry do not block it, as in the engines.")] bool Clear,
    [property: Description("What blocks it first: none, startNotOpen or endNotOpen (that point is in no open space: space.at tells where it is), wall, floor or ceiling.")] SightBlock Block,
    [property: Description("The world point where the line is blocked, in world units; null when it is clear.")] WorldPoint? BlockedAt,
    [property: Description("The sector of the room the line was in when it was blocked; null when it is clear or when the point is over no room.")] SectorAddress? BlockedIn,
    [property: Description("The length of the line, in world units.")] int Length,
    [property: Description("How far the line runs from its start before it is blocked, in world units (the whole length when it is clear).")] int ClearLength,
    [property: Description("The slots of the rooms the line passes through, in order, as far as it runs.")] IReadOnlyList<int> Rooms,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
