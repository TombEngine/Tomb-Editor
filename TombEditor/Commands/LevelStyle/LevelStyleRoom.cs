#nullable enable

using System.ComponentModel;

namespace TombEditor.Commands.LevelStyle;

/// <summary>A room that puts a number of the level outside the range.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="Value">The number of the room alone.</param>
public sealed record LevelStyleRoom(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The name of the room.")] string Name,
    [property: Description("The same number for this room alone; for largeRooms its floor sectors.")] double Value);
