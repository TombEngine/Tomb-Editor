#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Building;

/// <summary>
/// The Building blocks command group: the Actions that build a corridor, a portal between touching rooms, a door with its trigger, stairs, a slope, a pit and
/// a ledge (<see cref="BuildingBlock"/>), each one undo step. The group claims no interactive command: the menus have no command that builds a whole block.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="connecting">The cores that join rooms, of the level that is open when a command runs.</param>
/// <param name="doors">The core that places doors, of the same level.</param>
/// <param name="floors">The cores that shape floors, of the same level.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class BuildingCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<RoomConnecting> connecting,
    ICurrent<DoorBuilding> doors,
    ICurrent<FloorBuilding> floors,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "build";

    /// <inheritdoc />
    protected override string CategoryKey => "Building.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<CorridorArguments, CorridorAnswer>(BuildingCommandIds.Corridor, "Building.Corridor", arguments => connecting.Value.Corridor(arguments));
        yield return Core<ConnectRoomsArguments, ConnectRoomsAnswer>(BuildingCommandIds.ConnectRooms, "Building.ConnectRooms", arguments => connecting.Value.ConnectRooms(arguments));
        yield return Core<DoorArguments, DoorAnswer>(BuildingCommandIds.Door, "Building.Door", arguments => doors.Value.Door(arguments));
        yield return Core<StairsArguments, RampAnswer>(BuildingCommandIds.Stairs, "Building.Stairs", arguments => floors.Value.Stairs(arguments));
        yield return Core<SlopeArguments, RampAnswer>(BuildingCommandIds.Slope, "Building.Slope", arguments => floors.Value.Slope(arguments));
        yield return Core<PitArguments, PitAnswer>(BuildingCommandIds.Pit, "Building.Pit", arguments => floors.Value.Pit(arguments));
        yield return Core<LedgeArguments, LedgeAnswer>(BuildingCommandIds.Ledge, "Building.Ledge", arguments => floors.Value.Ledge(arguments));
    }
}
