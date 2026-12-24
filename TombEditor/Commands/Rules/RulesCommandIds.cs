#nullable enable

namespace TombEditor.Commands.Rules;

/// <summary>
/// The ids of the Rules group: the movement limits of Lara that the level is judged by and the limits of its engine, and the commands that change the movement
/// limits of the level.
/// </summary>
public static class RulesCommandIds
{
    /// <summary>Reads the movement limits, the moves the engine has and the engine limits of the level (no arguments, answering <see cref="RulesAnswer"/>).</summary>
    public const string Get = "rules.get";

    /// <summary>Changes some of the movement limits of the level (<see cref="SetMovementArguments"/>, answering <see cref="MovementResult"/>).</summary>
    public const string SetMovement = "rules.set-movement";

    /// <summary>Puts the movement limits of the level back to the engine defaults (no arguments, answering <see cref="MovementResult"/>).</summary>
    public const string ResetMovement = "rules.reset-movement";

    /// <summary>Sets whether agents may make only square floors and ceilings (<see cref="SetOnlySquaresArguments"/>, answering <see cref="OnlySquaresResult"/>).</summary>
    public const string SetOnlySquares = "rules.set-only-squares";
}
