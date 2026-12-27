#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The Geometry command group: the interactive commands of the type <see cref="CommandType.Geometry"/>, which change the heights, the splits and the portals of the selected sectors.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class GeometryCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Geometry), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "geometry";
}
