#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Spatial;

/// <summary>
/// The Space command group: the Queries that read the level as space for Lara (<see cref="ISpatialServices"/>). The group claims no interactive command: none of
/// the menu commands asks these questions.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class SpatialCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ISpatialServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "space";

    /// <inheritdoc />
    protected override string CategoryKey => "Spatial.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<WorldPoint, PointAnswer>(SpatialCommandIds.At, "Spatial.At", services.At);
        yield return Query<SectorAddress, SectorAnswer>(SpatialCommandIds.Sector, "Spatial.Sector", services.Sector);
        yield return Query<ConnectionArguments, ConnectionAnswer>(SpatialCommandIds.Connection, "Spatial.Connection", services.Connection);
        yield return Query<RouteArguments, RouteAnswer>(SpatialCommandIds.Route, "Spatial.Route", services.Route);
        yield return Query<JumpArguments, JumpAnswer>(SpatialCommandIds.Jump, "Spatial.Jump", services.Jump);
        yield return Query<SightArguments, SightAnswer>(SpatialCommandIds.LineOfSight, "Spatial.LineOfSight", services.LineOfSight);
    }
}
