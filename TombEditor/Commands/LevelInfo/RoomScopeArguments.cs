#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelInfo;

/// <summary>The arguments of the queries that list the objects of a kind: <c>portals.list</c>, <c>triggers.list</c>, <c>lights.list</c> and <c>volumes.list</c>.</summary>
/// <param name="Room">The slot of the room to list, or <see langword="null"/> for every room.</param>
/// <param name="Offset">How many entries to skip, for the next page.</param>
/// <param name="Limit">The most entries to answer.</param>
public sealed record RoomScopeArguments(
    [property: Description("The slot of the room to list; without it every room of the level, in the order of the slots.")] int? Room = null,
    [property: Description("How many entries to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its entries.")] int Offset = 0,
    [property: Description("The most entries to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);
