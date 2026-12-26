#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Geometry command group: the interactive commands of the type <see cref="CommandType.Geometry"/> under their interactive ids (Interactive wrappers), and the Action cores
/// <c>geometry.*</c> that change the heights, the splits and the portals of the sectors of a room by explicit arguments (<see cref="ISectorServices"/>).
/// </summary>
public sealed class GeometryCommandContributor : CommandGroupContributor
{
    private readonly ICurrent<AgentSectorServices> _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="GeometryCommandContributor"/> class.
    /// </summary>
    /// <param name="runner">Runs the interactive commands.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the sector commands for an agent, of the level that is open when a command runs.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    public GeometryCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states, ICurrent<AgentSectorServices> services, ILocalizationService? text = null)
        : base(CommandGroupClaim.OfTypes(CommandType.Geometry), runner, states, text)
        => _services = services;

    /// <inheritdoc />
    public override string Contributor => "geometry";

    /// <inheritdoc />
    protected override string CategoryKey => "Geometry.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<RaiseArguments, SectorEditResult>(SectorCommandIds.Raise, "Geometry.Raise", arguments => _services.Value.Raise(arguments));
        yield return Core<RandomizeArguments, SectorEditResult>(SectorCommandIds.Randomize, "Geometry.Randomize", arguments => _services.Value.Randomize(arguments));
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Realign, "Geometry.Realign", arguments => _services.Value.Realign(arguments));
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.ConvertToQuads, "Geometry.ConvertToQuads", arguments => _services.Value.ConvertToQuads(arguments));
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Smooth, "Geometry.Smooth", arguments => _services.Value.Smooth(arguments));
        yield return Core<SurfaceStepArguments, SectorEditResult>(SectorCommandIds.Average, "Geometry.Average", arguments => _services.Value.Average(arguments));
        yield return Core<FlipSplitArguments, SectorEditResult>(SectorCommandIds.FlipSplit, "Geometry.FlipSplit", arguments => _services.Value.FlipSplit(arguments));
        yield return Core<GridWallsArguments, SectorEditResult>(SectorCommandIds.GridWalls, "Geometry.GridWalls", arguments => _services.Value.GridWalls(arguments));
        yield return Core<FlattenArguments, SectorEditResult>(SectorCommandIds.Flatten, "Geometry.Flatten", arguments => _services.Value.Flatten(arguments));
        yield return Core<ResetGeometryArguments, SectorEditResult>(SectorCommandIds.Reset, "Geometry.Reset", arguments => _services.Value.Reset(arguments));
        yield return Core<DetachHalvesArguments, SectorEditResult>(SectorCommandIds.DetachHalves, "Geometry.DetachHalves", arguments => _services.Value.DetachHalves(arguments));
        yield return Core<JoinHalvesArguments, SectorEditResult>(SectorCommandIds.JoinHalves, "Geometry.JoinHalves", arguments => _services.Value.JoinHalves(arguments));
        yield return Core<AddPortalArguments, SectorEditResult>(SectorCommandIds.AddPortal, "Geometry.AddPortal", arguments => _services.Value.AddPortal(arguments));
    }
}
