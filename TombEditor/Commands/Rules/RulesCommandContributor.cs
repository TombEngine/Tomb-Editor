#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Rules;

/// <summary>
/// The Rules command group: the Query that reads the movement limits and the engine limits of the level, and the Actions that change the movement limits
/// (<see cref="IRulesServices"/>). The group claims no interactive command: the level settings window edits the same setting with the other settings.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class RulesCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IRulesServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "rules";

    /// <inheritdoc />
    protected override string CategoryKey => "Rules.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RulesAnswer>(RulesCommandIds.Get, "Rules.Get", () => services.Value.Get());
        yield return Core<SetMovementArguments, MovementResult>(RulesCommandIds.SetMovement, "Rules.SetMovement", arguments => services.Value.SetMovement(arguments));
        yield return Core<MovementResult>(RulesCommandIds.ResetMovement, "Rules.ResetMovement", () => services.Value.ResetMovement());
        yield return Core<SetOnlySquaresArguments, OnlySquaresResult>(RulesCommandIds.SetOnlySquares, "Rules.SetOnlySquares", arguments => services.Value.SetOnlySquares(arguments));
    }
}
