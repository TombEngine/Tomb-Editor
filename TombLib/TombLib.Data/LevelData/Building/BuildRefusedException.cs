#nullable enable

using System;

namespace TombLib.LevelData.Building;

/// <summary>
/// Thrown by a planner of a building block when the level cannot take the block as asked: the message names the room, the sectors and the numbers that stop it,
/// and what to change. Nothing has been changed when it is thrown.
/// </summary>
/// <param name="message">Why the block cannot be built, in words for the agent or the user.</param>
public sealed class BuildRefusedException(string message) : Exception(message);
