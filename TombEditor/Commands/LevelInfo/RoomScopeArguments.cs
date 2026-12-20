#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelInfo;

/// <summary>The arguments of the queries that list the objects of a kind: <c>portals.list</c>, <c>triggers.list</c>, <c>lights.list</c> and <c>volumes.list</c>.</summary>
/// <param name="Room">The slot of the room to list, or <see langword="null"/> for every room.</param>
public sealed record RoomScopeArguments(
    [property: Description("The slot of the room to list; without it every room of the level, in the order of the slots.")] int? Room = null);
