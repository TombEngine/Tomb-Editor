#nullable enable

namespace TombEditor.Commands.AgentSession;

/// <summary>
/// The Query that reads what an agent did in its session (<c>edit.session-summary</c>): the undo steps that agents made, in order, with what each changed and whether it is still applied. It reads
/// the journal of the session, changes nothing, and answers a fingerprint of its values.
/// </summary>
/// <remarks>An offset or limit out of range throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/>.</remarks>
public interface IAgentSessionServices
{
    /// <summary>Lists the steps of the session, a page at a time.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The page.</returns>
    AgentSummaryResult Summary(AgentSummaryArguments arguments);

    /// <summary>Lists what changed in the level since it was saved or opened, whoever changed it, a page at a time and the newest change first (<c>edit.unsaved-changes</c>).</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The page.</returns>
    UnsavedChangesResult UnsavedChanges(UnsavedChangesArguments arguments);
}
