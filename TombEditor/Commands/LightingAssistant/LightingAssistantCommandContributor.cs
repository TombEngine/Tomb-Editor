#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LightingAssistant;

/// <summary>
/// The lighting assistant command group: the Queries <c>lights.levels</c> and <c>lights.check</c>, which estimate the light of rooms and report the rooms that are too dark or flat
/// (<see cref="ILightingAssistantServices"/>). They sit in the Lights category of the palette. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LightingAssistantCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILightingAssistantServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "lighting-assistant";

    /// <inheritdoc />
    protected override string CategoryKey => "LightingAssistant.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<RoomLightLevelsArguments, RoomLightLevelsResult>(LightingAssistantCommandIds.Levels, "LightingAssistant.Levels", arguments => services.Value.Levels(arguments));
        yield return Query<LightingCheckArguments, LightingCheckResult>(LightingAssistantCommandIds.Check, "LightingAssistant.Check", arguments => services.Value.Check(arguments));
    }
}
