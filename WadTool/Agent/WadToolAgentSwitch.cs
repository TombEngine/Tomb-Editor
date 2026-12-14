#nullable enable

using NLog;
using WadTool.Settings;

namespace WadTool.Agent;

/// <summary>
/// The switch of the agent bridge. The settings file on the disk is the truth, and the check fails closed: an agent goes ahead only when the file clearly says on and this window's own setting
/// is on (DECISIONS-SUITE G.32).
/// </summary>
/// <remarks>
/// <para>
/// Each window keeps its own copy of the settings and learns of another window's write only when it writes itself, and a merge of the unwritten state of a window with the file failed open in
/// every round of review. <see cref="IsAllowed"/> therefore reads the file fresh before the user is asked to approve a command and before every run of an agent, without any unwritten change of
/// this window, and it changes no state. A file that is missing, locked, damaged or of a newer version, and a file that says off, all refuse.
/// </para>
/// <para>
/// <see cref="Follow"/> is for the watcher of the file and the activation of the window: a file that says off turns this window off (which stops the pipe promptly), and a file that cannot be
/// read changes nothing.
/// </para>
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

    /// <summary>Tells whether an agent may be asked or run now.</summary>
    /// <returns><see langword="true"/> only when the file on the disk clearly says on and the setting of this window is on. It changes nothing.</returns>
    /// <remarks>
    /// It reads the file, so it is not for a hot path. The bridge calls it twice before a question, once more after an answer of yes, once before an action runs, and once per listed query at every
    /// call of a list or a query.
    /// </remarks>
    public bool IsAllowed()
        => _session.Store.Current.AgentBridgeEnabled && _session.Store.ReadAgentBridge() is PersistedSwitch.On;

    /// <summary>Follows the file: when it says off, this window turns the bridge off too.</summary>
    /// <returns>What the file said.</returns>
    public PersistedSwitch Follow()
    {
        var persisted = _session.Store.ReadAgentBridge();

        if (persisted is not PersistedSwitch.Off)
            return persisted;

        s_logger.Info("The agent bridge was turned off in the settings file, so this window turns it off too.");

        // The controller follows the change of the value and stops the pipe. The session then takes the file back, so Options shows it; the take-back writes nothing when nothing differs.
        if (_session.Store.Current.AgentBridgeEnabled)
            _session.Store.Update(static current => current with { AgentBridgeEnabled = false });

        _session.Sync();

        return persisted;
    }
}
