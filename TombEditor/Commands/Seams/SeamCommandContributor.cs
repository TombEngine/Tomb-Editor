#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Seams;

/// <summary>
/// The Seams command group: the Query that checks the room geometry for T-junctions (<see cref="ISeamServices"/>). It sits in the Sectors category of the palette, beside the
/// geometry commands that fix what it finds. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class SeamCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ISeamServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "seams";

    /// <inheritdoc />
    protected override string CategoryKey => "Seams.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<SeamListArguments, SeamListResult>(SeamCommandIds.List, "Seams.List", arguments => services.Value.List(arguments));
    }
}
