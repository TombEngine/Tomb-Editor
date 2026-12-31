#nullable enable

namespace TombEditor.Commands.Texturing;

/// <summary>
/// The Texturing command group: every interactive command of the type Textures but the three of the portal opacity.
/// </summary>
/// <remarks>
/// <para>
/// The commands work on the selected texture, the selected sectors and the texture files of the level (<see cref="TexturingInteractiveCommands"/>). The search and the remap open windows of feature
/// slices, which the command groups do not reference, so their bodies stay in the command table.
/// </para>
/// <para>
/// The three commands of the portal opacity (<c>ToggleNoOpacity</c>, <c>ToggleOpacity</c>, <c>ToggleOpacity2</c>) are typed Textures but change a property of the selected portal, as the
/// toggle of the classic portal mirror does; the Sectors group claims them beside that toggle (<see cref="SectorsCommandContributor.PortalOpacityCommandIds"/>).
/// </para>
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class TexturingCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Textures).Excluding([.. SectorsCommandContributor.PortalOpacityCommandIds]), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "texturing";
}
