#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombEditor.Sessions;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Triggers;

/// <summary>
/// The Triggers command group: the Query <c>triggers.options</c> and the Actions <c>triggers.add</c> and <c>triggers.edit</c> (<see cref="ITriggerServices"/>). The group claims no interactive command:
/// the Add trigger command of the menu opens the trigger window for the selected sectors, so it stays an Interactive command of the Objects group (<see cref="Objects.ObjectsCommandContributor"/>).
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores, of the level that is open when a command runs.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class TriggersCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    ICurrent<ITriggerServices> services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "triggers";

    /// <inheritdoc />
    protected override string CategoryKey => "Triggers.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TriggerOptionsArguments, TriggerOptionsResult>(TriggersCommandIds.Options, "Triggers.Options", arguments => services.Value.Options(arguments));
        yield return Core<AddTriggerArguments, TriggerResult>(TriggersCommandIds.Add, "Triggers.Add", arguments => services.Value.Add(arguments));
        yield return Core<EditTriggerArguments, TriggerResult>(TriggersCommandIds.Edit, "Triggers.Edit", arguments => services.Value.Edit(arguments));
    }
}
