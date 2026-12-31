#nullable enable

using System.Collections.Generic;

namespace TombEditor.Commands.View;

/// <summary>
/// The View command group: the interactive commands of the type <see cref="CommandType.View"/> and the toggle of the fly mode (typed <see cref="CommandType.General"/>) under their interactive ids (Interactive
/// wrappers), which move, fly and preview the camera of the 3D view and turn the drawing and the picking options of the viewport on and off. Their entries and bodies are in
/// <see cref="ViewInteractiveCommands"/> (the entry of the fly mode in <see cref="Modes.GeneralInteractiveCommands"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class ViewCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.View).Including([.. GeneralCommandIds]), runner, states)
{
    /// <summary>Gets the names of the interactive commands of the type <see cref="CommandType.General"/> that the group claims: the toggle of the fly mode of the camera.</summary>
    internal static IReadOnlyList<string> GeneralCommandIds { get; } = ["ToggleFlyMode"];

    /// <inheritdoc />
    public override string Contributor => "view";
}
