#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The Lights command group: the Actions <c>lights.*</c> that add, move and edit lights, set the ambient light and the sun light of rooms, and relight rooms (<see cref="ILightServices"/>), and,
/// under their interactive ids (Interactive wrappers), the interactive commands of the type <see cref="CommandType.Lighting"/> (the Add light commands of the menu, which start the placement of a light under
/// the mouse, <see cref="LightInteractiveCommands"/>) and the command that edits the ambient light of the selected room with the color picker (<c>EditAmbientLight</c>, typed <see cref="CommandType.Rooms"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LightsCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILightServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Lighting).Including("EditAmbientLight"), runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "lights";

    /// <inheritdoc />
    protected override string CategoryKey => "Lights.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<AddLightArguments, LightResult>(LightsCommandIds.Add, "Lights.Add", arguments => services.Value.Add(arguments));
        yield return Core<MoveLightArguments, LightResult>(LightsCommandIds.Move, "Lights.Move", arguments => services.Value.Move(arguments));
        yield return Core<EditLightArguments, LightResult>(LightsCommandIds.Edit, "Lights.Edit", arguments => services.Value.Edit(arguments));
        yield return Core<SetRoomAmbientArguments, RoomAmbientResult>(LightsCommandIds.SetRoomAmbient, "Lights.SetRoomAmbient", arguments => services.Value.SetRoomAmbient(arguments));
        yield return Core<SetRoomSunArguments, RoomSunResult>(LightsCommandIds.SetRoomSun, "Lights.SetRoomSun", arguments => services.Value.SetRoomSun(arguments));
        yield return Core<RelightArguments, RelightResult>(LightsCommandIds.Relight, "Lights.Relight", arguments => services.Value.Relight(arguments));
    }
}
