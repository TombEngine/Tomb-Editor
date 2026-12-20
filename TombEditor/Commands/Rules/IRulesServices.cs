#nullable enable

namespace TombEditor.Commands.Rules;

/// <summary>
/// The cores of the Rules group: the movement limits of Lara that the level is judged by, the moves and limits of its engine, and the edits of the movement limits,
/// which are a setting of the level (<see cref="TombLib.LevelData.LevelSettings.MovementProfile"/>).
/// </summary>
/// <remarks>
/// An edit is one undo step of the level settings, and none when nothing changes. A value outside its range, or a set of values that do not fit together, throws
/// <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>; a crawl height for an engine without crawling throws <see cref="CommandRefusedException"/>.
/// </remarks>
public interface IRulesServices
{
    /// <summary>Reads the movement limits of the level and the moves and limits of its engine.</summary>
    /// <returns>The rules of the level.</returns>
    RulesAnswer Get();

    /// <summary>Changes some of the movement limits of the level.</summary>
    /// <param name="arguments">The limits that change.</param>
    /// <returns>The movement limits after the change and what changed.</returns>
    MovementResult SetMovement(SetMovementArguments arguments);

    /// <summary>Puts the movement limits of the level back to the engine defaults.</summary>
    /// <returns>The movement limits after the change and what changed.</returns>
    MovementResult ResetMovement();
}
