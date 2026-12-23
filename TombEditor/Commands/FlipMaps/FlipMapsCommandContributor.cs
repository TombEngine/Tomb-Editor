#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.FlipMaps;

/// <summary>
/// The FlipMaps command group: the Query <c>flipMaps.list</c> and the Actions <c>flipMaps.add-room</c>, <c>flipMaps.remove-room</c> and <c>flipMaps.set-group</c> (<see cref="IFlipMapServices"/>).
/// The group claims no interactive command: the flip map of a room is chosen in the room options panel.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class FlipMapsCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IFlipMapServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "flip-maps";

    /// <inheritdoc />
    protected override string CategoryKey => "FlipMaps.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<FlipMapListArguments, FlipMapListResult>(FlipMapsCommandIds.List, "FlipMaps.List", services.List);
        yield return Core<AddFlipRoomArguments, FlipRoomResult>(FlipMapsCommandIds.AddRoom, "FlipMaps.AddRoom", services.AddRoom);
        yield return Core<RemoveFlipRoomArguments, RemoveFlipRoomResult>(FlipMapsCommandIds.RemoveRoom, "FlipMaps.RemoveRoom", services.RemoveRoom);
        yield return Core<SetFlipGroupArguments, FlipRoomResult>(FlipMapsCommandIds.SetGroup, "FlipMaps.SetGroup", services.SetGroup);
    }
}
