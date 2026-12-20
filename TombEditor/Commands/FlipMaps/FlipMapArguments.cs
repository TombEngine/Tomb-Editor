#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.FlipMaps;

/// <summary>The arguments of <c>flipMaps.list</c>.</summary>
/// <param name="Group">The group to list alone.</param>
/// <param name="Offset">How many groups to skip.</param>
/// <param name="Limit">The most groups to list.</param>
public sealed record FlipMapListArguments(
    [property: Description("The group to list alone; left out, every group that a room or a trigger uses.")] int? Group = null,
    [property: Description("How many groups to skip, from 0, for the next page.")] int Offset = 0,
    [property: Description("The most groups to list, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>flipMaps.add-room</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Group">The flip group.</param>
public sealed record AddFlipRoomArguments(
    [property: Description("The slot of the room that gets a flip room: a copy of it, with the objects that are copied to flip rooms, in a free slot. The room must have no flip room yet.")] int Room,
    [property: Description("The flip group of the pair, from 0 to the highest group of the game version (flipMaps.list gives it).")] int Group);

/// <summary>The arguments of <c>flipMaps.remove-room</c>.</summary>
/// <param name="Room">The slot of either room of the pair.</param>
public sealed record RemoveFlipRoomArguments(
    [property: Description("The slot of either room of the pair; the flip room is deleted with its objects, and the triggers of other rooms that point at it or at its objects are deleted too.")] int Room);

/// <summary>The arguments of <c>flipMaps.set-group</c>.</summary>
/// <param name="Room">The slot of either room of the pair.</param>
/// <param name="Group">The new flip group.</param>
public sealed record SetFlipGroupArguments(
    [property: Description("The slot of either room of the pair.")] int Room,
    [property: Description("The new flip group of the pair, from 0 to the highest group of the game version.")] int Group);
