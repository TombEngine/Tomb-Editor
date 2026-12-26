#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Rules;

/// <summary>
/// The Rules command group: the Query that reads the movement limits and the engine limits of the level, and the Actions that change the movement limits
/// (<see cref="IRulesServices"/>). The group claims no interactive command: the level settings window edits the same setting with the other settings.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class RulesCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IRulesServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "rules";

    /// <inheritdoc />
    protected override string CategoryKey => "Rules.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RulesAnswer>(RulesCommandIds.Get, "Rules.Get", services.Get);
        yield return Core<SetMovementArguments, MovementResult>(RulesCommandIds.SetMovement, "Rules.SetMovement", services.SetMovement);
        yield return Core<MovementResult>(RulesCommandIds.ResetMovement, "Rules.ResetMovement", services.ResetMovement);
        yield return Core<SetOnlySquaresArguments, OnlySquaresResult>(RulesCommandIds.SetOnlySquares, "Rules.SetOnlySquares", services.SetOnlySquares);
    }
}
