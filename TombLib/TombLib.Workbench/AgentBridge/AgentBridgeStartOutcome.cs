namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The outcome of <see cref="AgentBridgeHost.Start"/>.
/// </summary>
public enum AgentBridgeStartOutcome
{
    /// <summary>The bridge started and serves its pipe.</summary>
    Started,

    /// <summary>The bridge was already running; nothing changed.</summary>
    AlreadyRunning,

    /// <summary>The bridge did not start, because no approval prompt exists to ask the user with. Nothing is served unattended.</summary>
    NoApprovalPrompt,

    /// <summary>The bridge did not start, because another process (usually another instance of the application) serves the name.</summary>
    NameInUse,

    /// <summary>The bridge did not start, because the name is not valid.</summary>
    InvalidName,

    /// <summary>The bridge did not start for another reason, which the message names and the log records.</summary>
    Failed
}
