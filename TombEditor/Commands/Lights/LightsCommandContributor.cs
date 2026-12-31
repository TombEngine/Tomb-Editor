#nullable enable

namespace TombEditor.Commands.Lights;

/// <summary>
/// The Lights command group: the interactive commands of the type <see cref="CommandType.Lighting"/> (the Add light commands of the menu, which start the placement of a light under the mouse,
/// <see cref="LightInteractiveCommands"/>) and the command that edits the ambient light of the selected room with the color picker (<c>EditAmbientLight</c>, typed <see cref="CommandType.Rooms"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
public sealed class LightsCommandContributor(InteractiveCommandRunner runner, InteractiveCommandStates states)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Lighting).Including("EditAmbientLight"), runner, states)
{
    /// <inheritdoc />
    public override string Contributor => "lights";
}
