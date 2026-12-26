#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.Seams;

/// <summary>The arguments of <c>seams.list</c>.</summary>
/// <param name="Room">The slot of the room to check, or <see langword="null"/> for every room of the level.</param>
/// <param name="Area">The sectors of the room whose faces to report, or <see langword="null"/> for the whole room; only with a room.</param>
/// <param name="Offset">The number of findings to skip, for the next page.</param>
/// <param name="Limit">The most findings to answer.</param>
/// <param name="Rooms">The slots of the rooms to check, instead of one room.</param>
public sealed record SeamListArguments(
    [property: Description("The slot of the room to check; without room and rooms every room of the level, in the order of the slots.")] int? Room = null,
    [property: Description("The sectors whose faces to report, in the coordinates of the room; without it the whole room. Needs room (or rooms with exactly one room).")] SectorRect? Area = null,
    [property: Description("The number of findings to skip, to read the next page: the offset of the answer plus the findings it listed.")] int Offset = 0,
    [property: Description("The most findings to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit,
    [property: Description("The slots of several rooms to check, for example a room and its neighbors. Give room or rooms, not both.")] IReadOnlyList<int>? Rooms = null);
