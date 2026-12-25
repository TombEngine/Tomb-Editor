#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Spatial;

/// <summary>
/// The Space command group: the Queries that read the level as space for Lara (<see cref="ISpatialServices"/>). The group claims no interactive command: none of
/// the menu commands asks these questions.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class SpatialCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ISpatialServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "space";

    /// <inheritdoc />
    protected override string CategoryKey => "Spatial.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<WorldPoint, PointAnswer>(SpatialCommandIds.At, "Spatial.At", arguments => services.Value.At(arguments));
        yield return Query<SectorAddress, SectorAnswer>(SpatialCommandIds.Sector, "Spatial.Sector", arguments => services.Value.Sector(arguments));
        yield return Query<ConnectionArguments, ConnectionAnswer>(SpatialCommandIds.Connection, "Spatial.Connection", arguments => services.Value.Connection(arguments));
        yield return Query<RouteArguments, RouteAnswer>(SpatialCommandIds.Route, "Spatial.Route", arguments => services.Value.Route(arguments));
        yield return Query<JumpArguments, JumpAnswer>(SpatialCommandIds.Jump, "Spatial.Jump", arguments => services.Value.Jump(arguments));
        yield return Query<SightArguments, SightAnswer>(SpatialCommandIds.LineOfSight, "Spatial.LineOfSight", arguments => services.Value.LineOfSight(arguments));
    }
}
