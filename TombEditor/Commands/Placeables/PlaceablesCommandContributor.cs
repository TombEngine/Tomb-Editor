#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The Placeables command group: the Queries that list what the loaded wads of the level offer to place and that describe what these objects do (<see cref="IPlaceablesServices"/>). The group claims no interactive command: the content browser and
/// the item lists of the user interface stay as they are.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class PlaceablesCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IPlaceablesServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "placeables";

    /// <inheritdoc />
    protected override string CategoryKey => "Placeables.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PlaceableListArguments, PlaceableListResult>(PlaceablesCommandIds.List, "Placeables.List", services.List);
        yield return Query<PlaceableDescribeArguments, PlaceableDescribeResult>(PlaceablesCommandIds.Describe, "Placeables.Describe", services.Describe);
    }
}
