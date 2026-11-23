using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The explicit list of commands an agent may reach (T7): an exact id each, never a pattern, and nothing by default.
/// </summary>
/// <remarks>
/// <para>
/// The rule is the first of the bridge's two gates. A command that is not listed is left out of what the agent sees and answers
/// "not found" to a call, so an agent cannot probe for ids the host hides. The second gate is the approval of the user, which asks
/// before the first run of each listed command in a session (<see cref="IAgentApprovalPrompt"/>).
/// </para>
/// <para>
/// The commands that control the bridge itself (<see cref="ReservedPrefix"/>) can never be listed: an agent must not start, stop or
/// reconfigure the bridge that serves it. The library additionally refuses interactive commands and presets.
/// </para>
/// <para>
/// The rule is immutable and is read on bridge threads, once for each listed command and each call, so it holds no UI state.
/// </para>
/// </remarks>
public sealed class AgentAllowRule
{
    /// <summary>Gets the prefix of the ids of the commands that control the bridge, which no rule can allow.</summary>
    public const string ReservedPrefix = "agent.";

    private readonly FrozenSet<string> _commandIds;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentAllowRule"/> class.
    /// </summary>
    /// <param name="commandIds">The ids of the commands an agent may reach.</param>
    /// <exception cref="ArgumentException">An id is not a valid command id or belongs to the commands that control the bridge.</exception>
    public AgentAllowRule(IEnumerable<string> commandIds)
    {
        ArgumentNullException.ThrowIfNull(commandIds);

        string[] ids = [.. commandIds];

        foreach (string id in ids)
        {
            if (!CommandDescriptor.IsValidId(id))
                throw new ArgumentException($"'{id}' is not a valid command id.", nameof(commandIds));

            if (id.StartsWith(ReservedPrefix, StringComparison.Ordinal))
                throw new ArgumentException($"'{id}' controls the agent bridge and can never be allowed to an agent.", nameof(commandIds));
        }

        _commandIds = ids.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>Gets the rule that allows no command, the state of a bridge that was never configured.</summary>
    public static AgentAllowRule None { get; } = new([]);

    /// <summary>Gets the ids the rule allows.</summary>
    public IReadOnlyCollection<string> CommandIds => _commandIds;

    /// <summary>
    /// Tells whether an agent may reach a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="true"/> when its id is listed and does not control the bridge.</returns>
    public bool Allows(CommandDescriptor command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return !command.Id.StartsWith(ReservedPrefix, StringComparison.Ordinal) && _commandIds.Contains(command.Id);
    }

    /// <summary>
    /// Creates a rule that allows the commands of this one and more.
    /// </summary>
    /// <param name="commandIds">The ids to add.</param>
    /// <returns>The new rule.</returns>
    public AgentAllowRule With(IEnumerable<string> commandIds)
    {
        ArgumentNullException.ThrowIfNull(commandIds);

        return new AgentAllowRule(_commandIds.Concat(commandIds));
    }
}
