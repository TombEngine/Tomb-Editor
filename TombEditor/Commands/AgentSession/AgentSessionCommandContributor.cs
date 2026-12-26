#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Commands.AgentSession;

/// <summary>
/// The Agent session command group: the Queries that answer what agents changed in this session, step by step, for the user to review, and what anybody changed since the level was saved (<see cref="IAgentSessionServices"/>). The group
/// claims no interactive command.
/// </summary>
/// <param name="runner">Runs the interactive commands.</param>
/// <param name="states">Tells which commands are toggles and whether they are on.</param>
/// <param name="services">The queries.</param>
/// <param name="text">The language of the user, or <see langword="null"/> for the keys of the texts.</param>
public sealed class AgentSessionCommandContributor(
    InteractiveCommandRunner runner,
    InteractiveCommandStates states,
    IAgentSessionServices services,
    ILocalizationService? text = null)
    : CommandGroupContributor(CommandGroupClaim.None, runner, states, text)
{
    /// <inheritdoc />
    public override string Contributor => "agent-session";

    /// <inheritdoc />
    protected override string CategoryKey => "AgentSession.Category";

    /// <inheritdoc />
    protected override IEnumerable<CommandDescriptor> CreateCores()
    {
        yield return Query<AgentSummaryArguments, AgentSummaryResult>(AgentSessionCommandIds.Summary, "AgentSession.Summary", services.Summary);
        yield return Query<UnsavedChangesArguments, UnsavedChangesResult>(AgentSessionCommandIds.UnsavedChanges, "AgentSession.UnsavedChanges", services.UnsavedChanges);
    }
}
