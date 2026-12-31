namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// What the suite settings file of the agents says about the master switch of a tool, as a fresh read of the disk finds it.
/// </summary>
public enum AgentSwitchState
{
    /// <summary>The file cannot be read now: it is in use, damaged or of a newer version. It is never "on".</summary>
    Unreadable,

    /// <summary>The file says that the switch is off, or it does not exist or does not name the tool, which is the same.</summary>
    Off,

    /// <summary>The file says that the switch is on.</summary>
    On
}
