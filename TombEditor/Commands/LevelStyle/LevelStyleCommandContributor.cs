#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.LevelStyle;

/// <summary>
/// The LevelStyle command group: the Query that measures the proportions of the level and holds them against the sample levels of a design guide (<see cref="ILevelStyleServices"/>). It sits in the Rules
/// category of the palette, beside the guides. The group claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class LevelStyleCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ILevelStyleServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "level-style";

    /// <inheritdoc />
    protected override string CategoryKey => "LevelStyle.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<LevelStyleArguments, LevelStyleResult>(LevelStyleCommandIds.Measure, "LevelStyle.Measure", arguments => services.Value.Measure(arguments));
    }
}
