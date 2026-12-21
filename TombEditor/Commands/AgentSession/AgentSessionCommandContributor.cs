#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.AgentSession;

/// <summary>
/// The Agent session command group: the Query that answers what agents changed in this session, step by step, for the user to review (<see cref="IAgentSessionServices"/>). The group
/// claims no interactive command.
/// </summary>
/// <param name="editor">Gives the editor that the interactive commands run on.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The query.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs of an interactive command, or <see langword="null"/> for the window of the moment.</param>
public sealed class AgentSessionCommandContributor(
    EditorAccessor editor,
    InteractiveCommandStates states,
    IAgentSessionServices services,
    ILocalizationService? text = null,
    Func<IWindowOwner?>? getWindowOwner = null)
    : CommandGroupContributor(CommandGroupClaim.None, editor, states, text, getWindowOwner)
{
    /// <inheritdoc />
    public override string Contributor => "agent-session";

    /// <inheritdoc />
    protected override string CategoryKey => "AgentSession.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<AgentSummaryArguments, AgentSummaryResult>(AgentSessionCommandIds.Summary, "AgentSession.Summary", services.Summary);
    }
}
