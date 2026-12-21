#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.EnemyPathfinding;

/// <summary>
/// The Pathfinding command group: the Queries that read the enemy pathfinding data of the level without a compile (<see cref="IPathfindingServices"/>). They sit in the
/// Rooms category of the palette, beside the text views they draw on. The group claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class PathfindingCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IPathfindingServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "pathfinding";

    /// <inheritdoc />
    protected override string CategoryKey => "Pathfinding.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PathfindingSummaryArguments, PathfindingSummaryResult>(PathfindingCommandIds.Summary, "Pathfinding.Summary", services.Summary);
        yield return Query<PathfindingMapArguments, PathfindingMapResult>(PathfindingCommandIds.Map, "Pathfinding.Map", services.Map);
        yield return Query<PathfindingSectorArguments, PathfindingSectorResult>(PathfindingCommandIds.Sector, "Pathfinding.Sector", services.Sector);
        yield return Query<PathfindingReachArguments, PathfindingReachResult>(PathfindingCommandIds.Reach, "Pathfinding.Reach", services.Reach);
    }
}
