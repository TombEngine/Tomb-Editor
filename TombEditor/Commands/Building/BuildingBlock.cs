#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombEditor.Commands.Objects;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Building;
using TombLib.Utils;

namespace TombEditor.Commands.Building;

/// <summary>
/// What the cores of the building blocks (<see cref="RoomConnecting"/>, <see cref="DoorBuilding"/>, <see cref="FloorBuilding"/>) share. Each core plans its block over the level first, with the
/// planners of <c>TombLib.LevelData.Building</c>, checking its arguments against the movement limits of Lara and the rooms it touches, and refuses with the reason before anything changes; then
/// it runs the editor operations of the low-level commands, which the command run records as one undo step named after the command, and answers what it built.
/// </summary>
/// <remarks>
/// A core throws <see cref="CommandInvalidArgumentsException"/> for an argument that names nothing (a room that does not exist, an area outside its room) or is out of range, and
/// <see cref="CommandRefusedException"/> when the level cannot take the block. None reads or changes the selection of the user.
/// </remarks>
internal static class BuildingBlock
{
    /// <summary>Gets the movement limits of Lara that every block is checked by, as the level sets them for its game: the one place that reads them.</summary>
    /// <param name="level">The level.</param>
    /// <returns>The limits.</returns>
    public static MovementProfile ProfileOf(Level level)
        => MovementProfile.Of(level.Settings);

    /// <summary>Runs a planner. A refusal of a planner is a refusal of the command: nothing has changed, and the reason goes back to the agent.</summary>
    /// <typeparam name="T">The plan.</typeparam>
    /// <param name="plan">The planner.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="CommandRefusedException">The planner refuses the block.</exception>
    public static T Plan<T>(Func<T> plan)
    {
        try
        {
            return plan();
        }
        catch (BuildRefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Message, PopupType.Warning);
        }
    }

    /// <summary>Runs a check of a planner, as <see cref="Plan{T}"/> runs a planner.</summary>
    /// <param name="check">The check.</param>
    /// <exception cref="CommandRefusedException">The planner refuses the block.</exception>
    public static void Plan(Action check)
    {
        Plan(() =>
        {
            check();

            return true;
        });
    }

    /// <summary>Checks an argument that is more than 0.</summary>
    /// <param name="value">The value.</param>
    /// <param name="name">The name of the argument.</param>
    /// <param name="unit">The unit of the value, for the message.</param>
    /// <exception cref="CommandInvalidArgumentsException">The value is 0 or less.</exception>
    public static void RequirePositive(int value, string name, string unit)
    {
        if (value <= 0)
            throw new CommandInvalidArgumentsException($"{name} is {value}: pass more than 0 ({unit}).");
    }

    /// <summary>Gets the entry of an object that a block made.</summary>
    /// <param name="book">The addresses of the objects, read after the block was built.</param>
    /// <param name="instance">The object.</param>
    /// <returns>The entry.</returns>
    public static ObjectAddressBook.Entry EntryOf(ObjectAddressBook book, ObjectInstance instance)
        => book.Find(instance) ?? throw new InvalidOperationException("A new object of the block is in no room.");
}
