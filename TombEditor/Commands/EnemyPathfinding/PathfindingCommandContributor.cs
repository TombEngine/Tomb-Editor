#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>
/// The Pathfinding command group: the Queries that read the enemy pathfinding data of the level without a compile (<see cref="IPathfindingServices"/>). They sit in the
/// Rooms category of the palette, beside the text views they draw on. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class PathfindingCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IPathfindingServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "pathfinding";

    /// <inheritdoc />
    protected override string CategoryKey => "Pathfinding.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PathfindingSummaryArguments, PathfindingSummaryResult>(PathfindingCommandIds.Summary, "Pathfinding.Summary", arguments => services.Value.Summary(arguments));
        yield return Query<PathfindingMapArguments, PathfindingMapResult>(PathfindingCommandIds.Map, "Pathfinding.Map", arguments => services.Value.Map(arguments));
        yield return Query<PathfindingSectorArguments, PathfindingSectorResult>(PathfindingCommandIds.Sector, "Pathfinding.Sector", arguments => services.Value.Sector(arguments));
        yield return Query<PathfindingReachArguments, PathfindingReachResult>(PathfindingCommandIds.Reach, "Pathfinding.Reach", arguments => services.Value.Reach(arguments));
    }
}
