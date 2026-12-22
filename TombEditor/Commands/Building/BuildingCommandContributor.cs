#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Building;

/// <summary>
/// The Building blocks command group: the Actions that build a corridor, a portal between touching rooms, a door with its trigger, stairs, a slope, a pit and
/// a ledge (<see cref="IBuildingServices"/>), each one undo step. The group claims no interactive command: the menus have no command that builds a whole block.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores of the blocks.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class BuildingCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IBuildingServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "build";

    /// <inheritdoc />
    protected override string CategoryKey => "Building.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<CorridorArguments, CorridorAnswer>(BuildingCommandIds.Corridor, "Building.Corridor", services.Corridor);
        yield return Core<ConnectRoomsArguments, ConnectRoomsAnswer>(BuildingCommandIds.ConnectRooms, "Building.ConnectRooms", services.ConnectRooms);
        yield return Core<DoorArguments, DoorAnswer>(BuildingCommandIds.Door, "Building.Door", services.Door);
        yield return Core<StairsArguments, RampAnswer>(BuildingCommandIds.Stairs, "Building.Stairs", services.Stairs);
        yield return Core<SlopeArguments, RampAnswer>(BuildingCommandIds.Slope, "Building.Slope", services.Slope);
        yield return Core<PitArguments, PitAnswer>(BuildingCommandIds.Pit, "Building.Pit", services.Pit);
        yield return Core<LedgeArguments, LedgeAnswer>(BuildingCommandIds.Ledge, "Building.Ledge", services.Ledge);
    }
}
