#nullable enable

using NLog;
using System;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Agent;

/// <summary>
/// Saves a backup copy of each level that an agent works on in a session (<see cref="LevelAgentBackup"/>), before the first action of an agent on that level.
/// </summary>
/// <remarks>
/// <para>
/// The gate of every action of an agent asks for the backup (<see cref="EnsureBackedUp"/>) on the UI thread, which owns the level, so no edit and no save of an agent comes before it. A level that
/// is opened or created during the session, by the agent or by the user, is another level and gets a backup of its own. Connecting alone writes nothing, and the next session, after the last agent
/// left, begins anew.
/// </para>
/// <para>
/// A backup that cannot be written (a level folder that is gone or read-only, or a level that the writer refuses) is logged, and the user is told with a warning; the agent goes on, and its steps can still be undone.
/// </para>
/// </remarks>
public sealed class TombEditorAgentSessionBackup : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly TombEditorAgentSession _session;
    private readonly ILevelSessionHost _sessions;
    private readonly LevelAgentBackup _backup;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _text;

    // The level that this session backed up last. The reference is weak, so a level that the user closed is not kept in memory until the agent leaves.
    private WeakReference<Level>? _backedUp;

    /// <summary>Initializes a new instance of the <see cref="TombEditorAgentSessionBackup"/> class.</summary>
    /// <param name="session">Tells when an agent session ends.</param>
    /// <param name="sessions">Gives the open level, which the agent works on.</param>
    /// <param name="backup">Writes the backup of the level.</param>
    /// <param name="notifications">Tells the user of a failed backup.</param>
    /// <param name="text">The texts of the program.</param>
    public TombEditorAgentSessionBackup(TombEditorAgentSession session, ILevelSessionHost sessions, LevelAgentBackup backup, INotificationService notifications, ILocalizationService text)
    {
        _session = session;
        _sessions = sessions;
        _backup = backup;
        _notifications = notifications;
        _text = text;

        _session.Ended += HandleEnded;
    }

    /// <summary>Writes a backup of the open level unless this session has one. Call it on the UI thread before an action of an agent runs.</summary>
    public void EnsureBackedUp()
    {
        if (_sessions.Current?.Level is not { } level)
            return;

        if (_backedUp is not null && _backedUp.TryGetTarget(out Level? backedUp) && ReferenceEquals(backedUp, level))
            return;

        _backedUp = new WeakReference<Level>(level);

        try
        {
            if (_backup.BackUp() is { } path)
                s_logger.Info("Saved a backup of the level for the agent session: {Path}", path);
        }
        catch (Exception exception)
        {
            // The backup is a courtesy copy: whatever stops it, the agent goes on and the user is warned.
            s_logger.Warn(exception, "The backup of the level for the agent session could not be saved.");
            _notifications.Notify(_text.Format("~TombEditor.Agent.BackupFailed", exception.Message), PopupType.Warning);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _session.Ended -= HandleEnded;
    }

    private void HandleEnded(object? sender, EventArgs e)
        => _backedUp = null;
}
