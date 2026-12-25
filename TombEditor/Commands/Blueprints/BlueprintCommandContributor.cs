#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Blueprints;

/// <summary>
/// The Blueprints command group: <c>rooms.build</c>, which builds or reshapes a room from a text blueprint (<see cref="IBlueprintServices"/>). It sits in the Rooms category of
/// the palette and claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class BlueprintCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IBlueprintServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "blueprints";

    /// <inheritdoc />
    protected override string CategoryKey => "Blueprints.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Core<BuildRoomArguments, BuildRoomResult>(BlueprintCommandIds.Build, "Blueprints.Build", arguments => services.Value.Build(arguments));
    }
}
