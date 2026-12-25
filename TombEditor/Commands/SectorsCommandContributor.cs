#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands;

/// <summary>
/// The Sectors command group: the 17 interactive commands of the type <see cref="CommandType.Sectors"/>, the toggle of the classic portal mirror of the selected portal (typed
/// <see cref="CommandType.Rooms"/>) and the three settings of the opacity of the selected portal (typed <see cref="CommandType.Textures"/>, <see cref="PortalOpacityCommandIds"/>) under their interactive
/// ids (Interactive wrappers), and the Action cores <c>sectors.*</c> that set the type, the flags and the diagonal steps of the sectors of a room by explicit arguments
/// (<see cref="ISectorServices"/>).
/// </summary>
public sealed class SectorsCommandContributor : CommandGroupContributor
{
    private readonly ISectorServices _services;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorsCommandContributor"/> class.
    /// </summary>
    /// <param name="runner">Runs the interactive commands.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="services">The cores of the sector commands.</param>
    /// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
    public SectorsCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states, ISectorServices services, ILocalizationService? text = null)
        : base(CommandGroupClaim.OfTypes(CommandType.Sectors).Including(["ToggleClassicPortalMirror", .. PortalOpacityCommandIds]), runner, states, text)
        => _services = services;

    /// <summary>
    /// Gets the names of the interactive commands that set the opacity of the selected portal: none, solid faces and traversable faces. They are typed <see cref="CommandType.Textures"/>, whose
    /// other commands the Texturing group claims.
    /// </summary>
    internal static IReadOnlyList<string> PortalOpacityCommandIds { get; } = ["ToggleNoOpacity", "ToggleOpacity", "ToggleOpacity2"];

    /// <inheritdoc />
    public override string Contributor => "sectors";

    /// <inheritdoc />
    protected override string CategoryKey => "Sectors.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<GetSectorsArguments, SectorsResult>(SectorCommandIds.Get, "Sectors.Get", _services.Get);
        yield return Core<SetSectorKindArguments, SectorEditResult>(SectorCommandIds.SetKind, "Sectors.SetKind", _services.SetKind);
        yield return Core<SetSectorFlagArguments, SectorEditResult>(SectorCommandIds.SetFlag, "Sectors.SetFlag", _services.SetFlag);
        yield return Core<SetDiagonalArguments, SectorEditResult>(SectorCommandIds.SetDiagonal, "Sectors.SetDiagonal", _services.SetDiagonal);
        yield return Core<SectorAreaArguments, SectorEditResult>(SectorCommandIds.ToggleForceFloorSolid, "Sectors.ToggleForceFloorSolid", _services.ToggleForceFloorSolid);
    }
}
