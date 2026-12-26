using System.Collections.Generic;
using TombLib.LevelData;

namespace TombEditor.Lighting;

/// <summary>
/// Sent on the messenger of the program after the lighting of rooms of the current level session was computed (<see cref="ILevelLighting"/>): in the lighting mode after a
/// change of their lights, and by a relight whatever the mode. A room whose lighting was only marked as outdated is not in it. One message per request that lit rooms, none
/// for a request that lit none; a lighting whose session ended sends nothing.
/// </summary>
/// <param name="Rooms">The rooms that were lit, each once, in the order in which they were given.</param>
public sealed record RoomsRelitMessage(IReadOnlyList<Room> Rooms);
