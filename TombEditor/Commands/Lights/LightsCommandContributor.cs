#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The Lights command group: the Actions <c>lights.*</c> that add, move and edit lights, set the ambient light and the sun light of rooms, and relight rooms (<see cref="ILightServices"/>), and,
/// under their interactive ids (Interactive wrappers), the interactive commands of the type <see cref="CommandType.Lighting"/> (the Add light commands of the menu, which start the placement of a light under
/// the mouse, <see cref="LightInteractiveCommands"/>) and the command that edits the ambient light of the selected room with the color picker (<c>EditAmbientLight</c>, typed <see cref="CommandType.Rooms"/>).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class LightsCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ILightServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.OfTypes(CommandType.Lighting).Including("EditAmbientLight"), editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "lights";

    /// <inheritdoc />
    protected override string CategoryKey => "Lights.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<AddLightArguments, LightResult>(LightsCommandIds.Add, "Lights.Add", services.Add);
        yield return Core<MoveLightArguments, LightResult>(LightsCommandIds.Move, "Lights.Move", services.Move);
        yield return Core<EditLightArguments, LightResult>(LightsCommandIds.Edit, "Lights.Edit", services.Edit);
        yield return Core<SetRoomAmbientArguments, RoomAmbientResult>(LightsCommandIds.SetRoomAmbient, "Lights.SetRoomAmbient", services.SetRoomAmbient);
        yield return Core<SetRoomSunArguments, RoomSunResult>(LightsCommandIds.SetRoomSun, "Lights.SetRoomSun", services.SetRoomSun);
        yield return Core<RelightArguments, RelightResult>(LightsCommandIds.Relight, "Lights.Relight", services.Relight);
    }
}
