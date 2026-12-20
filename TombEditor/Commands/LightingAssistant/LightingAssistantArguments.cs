#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.LightingAssistant;

/// <summary>The arguments of <c>lights.levels</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors to draw, or <see langword="null"/> for the whole room.</param>
/// <param name="MeantToBeDark">Whether the room is meant to be dark, or <see langword="null"/> to go by the tag of the room.</param>
public sealed record RoomLightLevelsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to draw, in the coordinates of the room; without it the whole room. The grids show at most 32 by 32 sectors: a larger area is cut from its lowest corner, and the answer says so in cut. The summary always covers the whole room.")] SectorRect? Area = null,
    [property: Description("Whether the room is meant to be dark (a crypt, a cave lit by a flare): such a room is neither too dark nor flat and gets no sun light. Without it, a room is meant to be dark when one of its tags is dark.")] bool? MeantToBeDark = null);

/// <summary>The arguments of <c>lights.check</c>.</summary>
/// <param name="Rooms">The slots of the rooms to check, or <see langword="null"/> for every room.</param>
/// <param name="DarkRooms">The slots of the rooms meant to be dark, besides those tagged dark.</param>
/// <param name="All">Whether to answer every checked room instead of only those with a problem.</param>
/// <param name="Offset">How many answered rooms to skip.</param>
/// <param name="Limit">The most rooms to answer.</param>
public sealed record LightingCheckArguments(
    [property: Description("The slots of the rooms to check; without it every room of the level.")] IReadOnlyList<int>? Rooms = null,
    [property: Description("The slots of the rooms that are meant to be dark (a crypt, a cave lit by a flare): they are neither too dark nor flat and get no sun light. Rooms tagged dark are meant to be dark too.")] IReadOnlyList<int>? DarkRooms = null,
    [property: Description("Whether to answer every checked room, with its measures; false by default, which answers only the rooms with a problem.")] bool All = false,
    [property: Description("How many answered rooms to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its rooms.")] int Offset = 0,
    [property: Description("The most rooms to answer, from 1 to 200; 50 by default.")] int Limit = LightingCheckArguments.DefaultLimit)
{
    /// <summary>The number of rooms that an answer holds when the arguments do not say.</summary>
    public const int DefaultLimit = 50;

    /// <summary>The most rooms that one answer holds.</summary>
    public const int MaxLimit = 200;
}
