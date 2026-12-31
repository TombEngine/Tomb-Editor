#nullable enable

namespace TombEditor.Commands.Volumes;

/// <summary>
/// The Volumes command group: the two commands of the Edit menu that open the event set editor, for the event sets of the volumes and for the global event sets (<c>EditVolumeEventSets</c> and
/// <c>EditGlobalEventSets</c>, typed <see cref="CommandType.Edit"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class VolumesCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.None.Including("EditVolumeEventSets", "EditGlobalEventSets"), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "volumes";
}
