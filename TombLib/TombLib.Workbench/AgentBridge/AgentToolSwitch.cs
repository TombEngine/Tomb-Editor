namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The master switch and the auto mode of one tool, read the way the bridge needs them: from the suite settings file as it is on the disk, failing closed.
/// </summary>
/// <remarks>
/// <para>
/// Each process keeps a copy of the file and learns of another process's write only through the watcher of the file, which can be late or fail. The checks of an agent's
/// call therefore read the file fresh, and an agent goes ahead only when the file clearly says on and the copy of this process says on as well. A file that is in use,
/// damaged or of a newer version refuses. The reads change no state.
/// </para>
/// <para>
/// The reads touch the disk, so they are for the calls of an agent and not for a hot path: the bridge makes one before it asks the user, one before an action runs and one
/// per listed query at every call of a list or a query.
/// </para>
/// </remarks>
public sealed class AgentToolSwitch
{
    private readonly SuiteAgentSettingsStore _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolSwitch"/> class.
    /// </summary>
    /// <param name="settings">The suite settings file of the agents.</param>
    /// <param name="tool">The tool whose switch this is.</param>
    public AgentToolSwitch(SuiteAgentSettingsStore settings, AgentTool tool)
    {
        _settings = settings;
        Tool = tool;
    }

    /// <summary>Gets the tool whose switch this is.</summary>
    public AgentTool Tool { get; }

    /// <summary>Tells whether an agent may be asked about or run a command of the tool now.</summary>
    /// <returns><see langword="true"/> only when the file clearly says on and the copy of this process says on.</returns>
    public bool IsAllowed()
        => _settings.Get(Tool.Id).Enabled && _settings.ReadSwitch(Tool.Id) is AgentSwitchState.On;

    /// <summary>Tells whether the allowed commands of an agent run without asking the user now.</summary>
    /// <returns><see langword="true"/> only when the file clearly says that the switch and auto mode are on, and the copy of this process says so too.</returns>
    public bool IsAutoMode()
    {
        AgentToolSettings cached = _settings.Get(Tool.Id);

        if (!cached.Enabled || !cached.AutoMode)
            return false;

        return _settings.ReadFresh(Tool.Id) is { Enabled: true, AutoMode: true };
    }
}
