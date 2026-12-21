#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.Triggers;

/// <summary>
/// The Triggers command group: the Query <c>triggers.options</c> and the Actions <c>triggers.add</c> and <c>triggers.edit</c> (<see cref="ITriggerServices"/>). The group claims no interactive command:
/// the Add trigger command of the menu opens the trigger window for the selected sectors, so it stays an Interactive command of the Objects group (<see cref="Objects.ObjectsCommandContributor"/>).
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The cores.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class TriggersCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    ITriggerServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "triggers";

    /// <inheritdoc />
    protected override string CategoryKey => "Triggers.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<TriggerOptionsArguments, TriggerOptionsResult>(TriggersCommandIds.Options, "Triggers.Options", services.Options);
        yield return Core<AddTriggerArguments, TriggerResult>(TriggersCommandIds.Add, "Triggers.Add", services.Add);
        yield return Core<EditTriggerArguments, TriggerResult>(TriggersCommandIds.Edit, "Triggers.Edit", services.Edit);
    }
}
