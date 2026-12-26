#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The Placeables command group: the Queries that list what the loaded wads of the level offer to place and that describe what these objects do (<see cref="IPlaceablesServices"/>). The group claims no interactive command: the content browser and
/// the item lists of the user interface stay as they are.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class PlaceablesCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IPlaceablesServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "placeables";

    /// <inheritdoc />
    protected override string CategoryKey => "Placeables.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PlaceableListArguments, PlaceableListResult>(PlaceablesCommandIds.List, "Placeables.List", arguments => services.Value.List(arguments));
        yield return Query<PlaceableDescribeArguments, PlaceableDescribeResult>(PlaceablesCommandIds.Describe, "Placeables.Describe", arguments => services.Value.Describe(arguments));
    }
}
