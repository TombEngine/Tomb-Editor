#nullable enable

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>What one room adds to a number of a level.</summary>
/// <param name="Room">The room.</param>
/// <param name="Value">The number of the room alone.</param>
/// <param name="Weight">How much the room counts in the number of the level, for example its sectors.</param>
public sealed record RoomNumber(Room Room, double Value, double Weight);
