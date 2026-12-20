using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The agent settings of one tool of the suite: its master switch, its mode and the choices the user made about what Auto allows.
/// </summary>
/// <remarks>
/// The switch is off until the user turns it on, and the mode of a switch that was just turned on is <see cref="AgentMode.Auto"/>. A command the user made no choice about
/// follows its recommendation in Auto (<see cref="AgentPermission.IsRecommended"/>), so <see cref="AutoChoices"/> holds only what differs from it, and a new command of a later
/// version gets its recommendation instead of a stale choice.
/// </remarks>
public sealed record AgentToolSettings
{
    /// <summary>Gets the settings of a tool the user never set up: the switch off, the mode Auto, every command at its recommendation.</summary>
    public static AgentToolSettings Off { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the master switch is on: the tool serves its bridge, and an agent can reach the commands that the tool lists.
    /// </summary>
    public bool Enabled { get; init; }

    /// <summary>Gets how much an agent may do without asking the user while the switch is on.</summary>
    public AgentMode Mode { get; init; } = AgentMode.Auto;

    /// <summary>
    /// Gets the choices of the user about Auto, by command id: <see langword="true"/> runs a command without asking in Auto, <see langword="false"/> asks first. Ask before
    /// every edit and Full control do not read them.
    /// </summary>
    public IReadOnlyDictionary<string, bool> AutoChoices { get; init; } = FrozenDictionary<string, bool>.Empty;

    /// <summary>
    /// Makes the settings with a choice about one command in Auto. A choice that equals the recommendation is not kept, so the command follows its recommendation again.
    /// </summary>
    /// <param name="permission">The command.</param>
    /// <param name="runsWithoutAsking">Whether Auto runs the command without asking the user.</param>
    /// <returns>The new settings.</returns>
    public AgentToolSettings WithAutoChoice(AgentPermission permission, bool runsWithoutAsking)
    {
        Dictionary<string, bool> choices = new(AutoChoices, StringComparer.Ordinal);

        if (runsWithoutAsking == permission.IsRecommended)
            choices.Remove(permission.CommandId);
        else
            choices[permission.CommandId] = runsWithoutAsking;

        return this with { AutoChoices = choices.ToFrozenDictionary(StringComparer.Ordinal) };
    }

    /// <summary>
    /// Makes the settings with every command of Auto at its recommendation. The switch and the mode stay as they are.
    /// </summary>
    /// <returns>The new settings.</returns>
    public AgentToolSettings WithRecommendedAutoChoices()
        => this with { AutoChoices = FrozenDictionary<string, bool>.Empty };

    /// <summary>
    /// Tells whether two settings hold the same values.
    /// </summary>
    /// <param name="other">The other settings.</param>
    /// <returns><see langword="true"/> when the switch, the mode and every choice are equal.</returns>
    public bool HasSameValues(AgentToolSettings other)
    {
        if (Enabled != other.Enabled || Mode != other.Mode || AutoChoices.Count != other.AutoChoices.Count)
            return false;

        return AutoChoices.All(choice => other.AutoChoices.TryGetValue(choice.Key, out bool value) && value == choice.Value);
    }
}
