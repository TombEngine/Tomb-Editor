using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The agent settings of one tool of the suite: its master switch, its auto mode and the choices the user made about single commands.
/// </summary>
/// <remarks>
/// Everything is off until the user turns it on. A command the user made no choice about follows its recommendation (<see cref="AgentPermission.IsRecommended"/>), so
/// <see cref="CommandChoices"/> holds only what differs from it, and a new command of a later version gets its recommendation instead of a stale choice.
/// </remarks>
public sealed record AgentToolSettings
{
    /// <summary>Gets the settings of a tool the user never set up: the switch off, auto mode off, every command at its recommendation.</summary>
    public static AgentToolSettings Off { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the master switch is on: the tool serves its bridge, and an agent can reach the commands that are allowed.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>
    /// Gets a value indicating whether the allowed commands of an agent run without asking the user first. Queries never ask once the switch is on.
    /// </summary>
    public bool AutoMode { get; init; }

    /// <summary>Gets the choices of the user by command id: <see langword="true"/> allows a command, <see langword="false"/> refuses it.</summary>
    public IReadOnlyDictionary<string, bool> CommandChoices { get; init; } = FrozenDictionary<string, bool>.Empty;

    /// <summary>
    /// Makes the settings with a choice about one command. A choice that equals the recommendation is not kept, so the command follows its recommendation again.
    /// </summary>
    /// <param name="permission">The command.</param>
    /// <param name="allowed">Whether the agent may reach it.</param>
    /// <returns>The new settings.</returns>
    public AgentToolSettings WithCommand(AgentPermission permission, bool allowed)
    {
        Dictionary<string, bool> choices = new(CommandChoices, StringComparer.Ordinal);

        if (allowed == permission.IsRecommended)
            choices.Remove(permission.CommandId);
        else
            choices[permission.CommandId] = allowed;

        return this with { CommandChoices = choices.ToFrozenDictionary(StringComparer.Ordinal) };
    }

    /// <summary>
    /// Makes the settings with every command at its recommendation. The switch and auto mode stay as they are.
    /// </summary>
    /// <returns>The new settings.</returns>
    public AgentToolSettings WithRecommendedCommands()
        => this with { CommandChoices = FrozenDictionary<string, bool>.Empty };

    /// <summary>
    /// Tells whether two settings hold the same values.
    /// </summary>
    /// <param name="other">The other settings.</param>
    /// <returns><see langword="true"/> when the switch, auto mode and every choice are equal.</returns>
    public bool HasSameValues(AgentToolSettings other)
    {
        if (Enabled != other.Enabled || AutoMode != other.AutoMode || CommandChoices.Count != other.CommandChoices.Count)
            return false;

        return CommandChoices.All(choice => other.CommandChoices.TryGetValue(choice.Key, out bool value) && value == choice.Value);
    }
}
