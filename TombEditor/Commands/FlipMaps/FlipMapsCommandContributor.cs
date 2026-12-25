#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.FlipMaps;

/// <summary>
/// The FlipMaps command group: the Query <c>flipMaps.list</c> and the Actions <c>flipMaps.add-room</c>, <c>flipMaps.remove-room</c> and <c>flipMaps.set-group</c> (<see cref="IFlipMapServices"/>).
/// The group claims no interactive command: the flip map of a room is chosen in the room options panel.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class FlipMapsCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IFlipMapServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "flip-maps";

    /// <inheritdoc />
    protected override string CategoryKey => "FlipMaps.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<FlipMapListArguments, FlipMapListResult>(FlipMapsCommandIds.List, "FlipMaps.List", arguments => services.Value.List(arguments));
        yield return Core<AddFlipRoomArguments, FlipRoomResult>(FlipMapsCommandIds.AddRoom, "FlipMaps.AddRoom", arguments => services.Value.AddRoom(arguments));
        yield return Core<RemoveFlipRoomArguments, RemoveFlipRoomResult>(FlipMapsCommandIds.RemoveRoom, "FlipMaps.RemoveRoom", arguments => services.Value.RemoveRoom(arguments));
        yield return Core<SetFlipGroupArguments, FlipRoomResult>(FlipMapsCommandIds.SetGroup, "FlipMaps.SetGroup", arguments => services.Value.SetGroup(arguments));
    }
}
