using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program after a level became the open level of the editor (<see cref="ILevelOpener.Open"/>): its level session is current and the session of the
/// previous level ended. What the level brings is announced after it (<see cref="ILevelOpener.Open"/>), and the new level is marked as saved at the end, so a change that a
/// recipient reports does not leave the new level marked as changed.
/// </summary>
/// <param name="PreviousLevel">The level that was open before, or <see langword="null"/> when this is the first.</param>
/// <param name="PreviousRooms">The rooms that were selected in the previous level, the selected room first; empty when this is the first level.</param>
/// <param name="Session">The level session of the new level.</param>
public sealed record LevelOpenedMessage(Level? PreviousLevel, IReadOnlyList<Room> PreviousRooms, LevelSession Session);
