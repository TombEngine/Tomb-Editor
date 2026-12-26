#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Playability;

/// <summary>
/// The Playability command group: the Query that plays the level through from Lara's start (<see cref="IPlayabilityServices"/>). It sits in the Level build category of the palette,
/// beside the level checks, whose <c>playability</c> check reports the same problems. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class PlayabilityCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<IPlayabilityServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "playability";

    /// <inheritdoc />
    protected override string CategoryKey => "Playability.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<PlayabilityArguments, PlayabilityResult>(PlayabilityCommandIds.Check, "Playability.Check", arguments => services.Value.Check(arguments));
    }
}
