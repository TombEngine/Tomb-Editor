#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.FlipMaps;

/// <summary>A base room and its flip room.</summary>
/// <param name="BaseRoom">The slot of the base room.</param>
/// <param name="BaseName">The name of the base room.</param>
/// <param name="FlipRoom">The slot of the flip room.</param>
/// <param name="FlipName">The name of the flip room.</param>
/// <param name="Group">The flip group of the pair.</param>
public sealed record FlipPairInfo(
    [property: Description("The slot of the base room, which the game shows while the group is off.")] int BaseRoom,
    [property: Description("The name of the base room.")] string BaseName,
    [property: Description("The slot of the flip room, which the game shows while the group is on.")] int FlipRoom,
    [property: Description("The name of the flip room.")] string FlipName,
    [property: Description("The flip group of the pair.")] int Group);

/// <summary>A flip group with its rooms and triggers.</summary>
/// <param name="Group">The number of the group.</param>
/// <param name="Pairs">The room pairs of the group.</param>
/// <param name="Triggers">The triggers that act on the group.</param>
public sealed record FlipGroupInfo(
    [property: Description("The number of the group, from 0.")] int Group,
    [property: Description("The room pairs of the group, which swap together.")] IReadOnlyList<FlipPairInfo> Pairs,
    [property: Description("The triggers of the target types flipMap, flipOn and flipOff whose target is the group, with their addresses.")] IReadOnlyList<TriggerEntry> Triggers);

/// <summary>What <c>flipMaps.list</c> answers.</summary>
/// <param name="Engine">The game version.</param>
/// <param name="MaxGroup">The highest group.</param>
/// <param name="FreeSlots">The number of free room slots.</param>
/// <param name="Groups">The groups of the page.</param>
/// <param name="Total">The number of groups.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of groups after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record FlipMapListResult(
    [property: Description("The game version of the level.")] TRVersion.Game Engine,
    [property: Description("The highest flip group that the editor offers for the game version: 254 in Tomb Engine, 9 in TR4 and in TRX when the level uses the flip groups of TRX, 0 in TR1, TR2 and TR3, where all rooms flip together, 14 otherwise.")] int MaxGroup,
    [property: Description("The number of free room slots; each new flip room takes one.")] int FreeSlots,
    [property: Description("The groups of the page, in the order of their numbers.")] IReadOnlyList<FlipGroupInfo> Groups,
    [property: Description("The number of groups that a room or a trigger uses (or 1 or 0 with a group named).")] int Total,
    [property: Description("The number of groups skipped before the page.")] int Offset,
    [property: Description("The number of groups after the page; pass offset plus the number of groups of the page for the next one.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>flipMaps.add-room</c> and <c>flipMaps.set-group</c> answer.</summary>
/// <param name="Pair">The room pair after the change.</param>
/// <param name="Changed">Whether anything changed.</param>
public sealed record FlipRoomResult(
    [property: Description("The room pair after the change.")] FlipPairInfo Pair,
    [property: Description("Whether anything changed; false when the pair was already in the group, and then no undo step was made.")] bool Changed);

/// <summary>What <c>flipMaps.remove-room</c> answers.</summary>
/// <param name="BaseRoom">The slot of the base room.</param>
/// <param name="RemovedRoom">The slot that the flip room had.</param>
/// <param name="Group">The group that the pair had.</param>
/// <param name="RemovedTriggers">The number of triggers deleted in other rooms.</param>
public sealed record RemoveFlipRoomResult(
    [property: Description("The slot of the base room, which stays and has no flip group any more.")] int BaseRoom,
    [property: Description("The slot that the deleted flip room had, which is free now.")] int RemovedRoom,
    [property: Description("The flip group that the pair had.")] int Group,
    [property: Description("The number of triggers in other rooms that pointed at the flip room or its objects and were deleted with it.")] int RemovedTriggers);
