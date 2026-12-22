using System;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The master switch and the mode of one tool, with the commands an agent can reach, read the way the bridge needs them: from the suite settings file as it is on the disk,
/// failing closed.
/// </summary>
/// <remarks>
/// <para>
/// Each process keeps a copy of the file and learns of another process's write only through the watcher of the file, which can be late or fail. The checks of an agent's
/// call therefore read the file fresh, and an agent goes ahead only when the file clearly says so and the copy of this process says so as well. A file that is in use,
/// damaged or of a newer version refuses, and a call that would run without a question asks instead. The reads change no state.
/// </para>
/// <para>
/// The reads touch the disk, so they are for the calls of an agent and not for a hot path: the bridge makes one before it asks the user, one before an action runs and one
/// per listed query at every call of a list or a query.
/// </para>
/// </remarks>
public sealed class AgentToolSwitch
{
    private readonly SuiteAgentSettingsStore _settings;
    private readonly Lazy<AgentPermissionSet> _permissions;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolSwitch"/> class.
    /// </summary>
    /// <param name="settings">The suite settings file of the agents.</param>
    /// <param name="tool">The tool whose switch this is.</param>
    /// <param name="permissions">
    /// Builds the commands an agent can reach, once the catalog of the tool is complete; it runs at the first read of <see cref="Permissions"/>, which the controller of the
    /// bridge makes when it starts.
    /// </param>
    public AgentToolSwitch(SuiteAgentSettingsStore settings, AgentTool tool, Func<AgentPermissionSet> permissions)
    {
        _settings = settings;
        _permissions = new Lazy<AgentPermissionSet>(permissions);
        Tool = tool;
    }

    /// <summary>Gets the tool whose switch this is.</summary>
    public AgentTool Tool { get; }

    /// <summary>Gets the commands an agent can reach, with their recommendations for Auto.</summary>
    public AgentPermissionSet Permissions => _permissions.Value;

    /// <summary>Tells whether an agent may be asked about or run a command of the tool now.</summary>
    /// <returns><see langword="true"/> only when the file clearly says on and the copy of this process says on.</returns>
    public bool IsAllowed()
        => _settings.Get(Tool.Id).Enabled && _settings.ReadSwitch(Tool.Id) is AgentSwitchState.On;

    /// <summary>
    /// Tells whether an agent may see and call a command of the tool now: the switch is on and, for a command that only Full control reaches, the mode is Full control
    /// (<see cref="AgentPermissionSet.IsReachable"/>).
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns><see langword="true"/> only when the copy of this process and the file on the disk both say so.</returns>
    public bool IsOpenFor(string commandId)
    {
        if (!Permissions.IsReachable(_settings.Get(Tool.Id), commandId))
            return false;

        return _settings.ReadFresh(Tool.Id) is { } fresh && Permissions.IsReachable(fresh, commandId);
    }

    /// <summary>
    /// Tells whether an agent may see and call a command now, for a tool whose gate of the runs refuses every action while the command is closed (<see cref="AgentRunGuard"/>):
    /// the file is read for a query, which passes no gate, and for a command that only Full control reaches, which must not even be seen in another mode. Any other action is
    /// open here, so that a closed one reaches the gate, which refuses it with a reason the agent reads.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <returns><see langword="false"/> when the agent must not see the command now.</returns>
    public bool IsOpenBeforeGate(CommandDescriptor command)
    {
        if (command.Kind is CommandKind.Query || Permissions.Find(command.Id) is { IsFullControlOnly: true })
            return IsOpenFor(command.Id);

        return true;
    }

    /// <summary>Tells whether a call of an agent runs without asking the user now, as the mode of the tool says.</summary>
    /// <param name="command">The command the agent calls.</param>
    /// <returns>
    /// <see langword="true"/> only when the copy of this process and the file on the disk both let the command run without a question (<see cref="AgentPermissionSet.RunsWithoutAsking"/>).
    /// </returns>
    public bool RunsWithoutAsking(CommandDescriptor command)
    {
        if (!Permissions.RunsWithoutAsking(_settings.Get(Tool.Id), command.Id))
            return false;

        return _settings.ReadFresh(Tool.Id) is { } fresh && Permissions.RunsWithoutAsking(fresh, command.Id);
    }

    /// <summary>Tells whether the user chose the mode that asks about nothing.</summary>
    /// <returns><see langword="true"/> only when the copy of this process and the file on the disk both say that the switch is on and the mode is Full control.</returns>
    public bool IsFullControl()
    {
        return _settings.Get(Tool.Id) is { Enabled: true, Mode: AgentMode.FullControl }
            && _settings.ReadFresh(Tool.Id) is { Enabled: true, Mode: AgentMode.FullControl };
    }
}
