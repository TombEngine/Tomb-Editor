#nullable enable

namespace TombEditor.Commands;

/// <summary>
/// The Rooms command group: the interactive commands of the type <see cref="CommandType.Rooms"/>.
/// </summary>
/// <remarks>
/// <para>
/// Two commands of the type are claimed by other groups: the ambient light by the Lights group, and the toggle of the classic portal mirror, which works on the selected portal, by the Sectors
/// group. The entries of the type, and the bodies of the commands that ask the user in the middle of their work, are in <see cref="RoomInteractiveCommands"/>.
/// </para>
/// <para>
/// The portal command (<c>AddPortal</c>) belongs to the Geometry group.
/// </para>
/// </remarks>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class RoomsCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(s_claim, runner, states)
{
    private static readonly CommandGroupClaim s_claim = CommandGroupClaim.OfTypes(CommandType.Rooms)
        .Excluding("EditAmbientLight", "ToggleClassicPortalMirror");

    /// <inheritdoc />
    public override string Contributor => "rooms";
}
