#nullable enable

using NLog;
using WadTool.Settings;

namespace WadTool.Agent;

/// <summary>
/// The switch of the agent bridge as the settings file holds it: the one source of truth for several windows of WadTool (DECISIONS-SUITE G.26).
/// </summary>
/// <remarks>
/// Each window keeps its own copy of the settings and learns of another window's write only when it writes itself, so a window in which the user turned the bridge off would leave the
/// window that serves running. The window that serves therefore reads the file before it asks the user to approve a command and before it runs one for an agent. When the file says off,
/// the window writes off into its own settings, which its bridge controller follows by stopping the pipe, and the call is refused.
/// </remarks>
public sealed class WadToolAgentSwitch
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly WadToolSettingsSession _session;

    /// <summary>Initializes a new instance of the <see cref="WadToolAgentSwitch"/> class.</summary>
    /// <param name="session">The settings session of this window.</param>
    public WadToolAgentSwitch(WadToolSettingsSession session)
        => _session = session;

    /// <summary>
    /// Gets or sets a value indicating whether the bridge controller watches the settings file, so a window in which the bridge was turned off stops the serving window at once and
    /// not at the next call of an agent. A test that checks the read at the call turns it off.
    /// </summary>
    internal bool WatchesFile { get; set; } = true;

    /// <summary>Reads the file and turns the bridge off here when the file says off.</summary>
    /// <returns><see langword="false"/> when the bridge is off in the file, and the call of the agent must be refused; <see langword="true"/> when it is on, or when the file cannot be read now.</returns>
    /// <remarks>
    /// The check decides on the document that the next write of this window would make (the file with this window's unwritten changes applied), so only this window's own unwritten choice
    /// of the bridge outranks the file, and a failed write of anything else does not.
    /// </remarks>
    public bool Verify()
    {
        var persisted = _session.Store.ReadPersisted();

        if (persisted is null || persisted.AgentBridgeEnabled)
            return true;

        s_logger.Info("The agent bridge was turned off in the settings file, so this window stops serving.");

        // The write is the user's choice made in another window, and the controller follows the change of the value. The session then takes the file back, so Options shows it; the
        // take-back runs also when the value here is off already (a retried write may have merged it in without a notice), and it writes nothing when nothing differs.
        if (_session.Store.Current.AgentBridgeEnabled)
            _session.Store.Update(static current => current with { AgentBridgeEnabled = false });

        _session.Sync();

        return false;
    }
}
