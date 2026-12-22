#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Playability;

/// <summary>
/// The Playability command group: the Query that plays the level through from Lara's start (<see cref="IPlayabilityServices"/>). It sits in the Level build category of the palette,
/// beside the level checks, whose <c>playability</c> check reports the same problems. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class PlayabilityCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IPlayabilityServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "playability";

    /// <inheritdoc />
    protected override string CategoryKey => "Playability.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PlayabilityArguments, PlayabilityResult>(PlayabilityCommandIds.Check, "Playability.Check", services.Check);
    }
}
