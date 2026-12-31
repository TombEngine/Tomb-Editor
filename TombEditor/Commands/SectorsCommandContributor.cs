#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands;

/// <summary>
/// The Sectors command group: the interactive commands of the type <see cref="CommandType.Sectors"/>, the toggle of the classic portal mirror of the selected portal (typed
/// <see cref="CommandType.Rooms"/>) and the three settings of the opacity of the selected portal (typed <see cref="CommandType.Textures"/>, <see cref="PortalOpacityCommandIds"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class SectorsCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Sectors).Including(["ToggleClassicPortalMirror", .. PortalOpacityCommandIds]), runner, states)
{
    /// <summary>
    /// Gets the names of the interactive commands that set the opacity of the selected portal: none, solid faces and traversable faces. They are typed <see cref="CommandType.Textures"/>, whose
    /// other commands the Texturing group claims.
    /// </summary>
    internal static IReadOnlyList<string> PortalOpacityCommandIds { get; } = ["ToggleNoOpacity", "ToggleOpacity", "ToggleOpacity2"];

    /// <inheritdoc />
    public override string Contributor => "sectors";
}
