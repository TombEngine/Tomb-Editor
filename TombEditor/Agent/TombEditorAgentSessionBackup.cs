#nullable enable

using NLog;
using System;
using TombEditor.Notifications;
using TombLib.Utils;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Agent;

/// <summary>
/// Saves the backup copy of the level once per agent session (<see cref="LevelAgentBackup"/>), before the first edit of an agent.
/// </summary>
/// <remarks>
/// <para>
/// The backup is written when the session starts (<see cref="TombEditorAgentSession.Started"/>) and, at the latest, by the gate of the first action of an agent
/// (<see cref="EnsureBackedUp"/>), whichever comes first: the start of a session is posted to the UI thread, so the gate is what guarantees that no edit of an agent comes before the
/// backup. Both run on the UI thread, which owns the level. The next session, after the last agent left, writes a new backup.
/// </para>
/// <para>
/// A backup that cannot be written (a level folder that is gone or read-only, or a level that the writer refuses) is logged, and the user is told with a warning; the agent goes on, and its steps can still be undone.
/// </para>
/// </remarks>
public sealed class TombEditorAgentSessionBackup : IDisposable
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly TombEditorAgentSession _session;
    private readonly LevelAgentBackup _backup;
    private readonly INotificationService _notifications;
    private readonly ILocalizationService _text;

    private bool _isBackedUp;

    /// <summary>Initializes a new instance of the <see cref="TombEditorAgentSessionBackup"/> class.</summary>
    /// <param name="session">Tells when an agent session starts and ends.</param>
    /// <param name="backup">Writes the backup of the level.</param>
    /// <param name="notifications">Tells the user of a failed backup.</param>
    /// <param name="text">The texts of the program.</param>
    public TombEditorAgentSessionBackup(TombEditorAgentSession session, LevelAgentBackup backup, INotificationService notifications, ILocalizationService text)
    {
        _session = session;
        _backup = backup;
        _notifications = notifications;
        _text = text;

        _session.Started += HandleStarted;
        _session.Ended += HandleEnded;
    }

    /// <summary>Writes the backup of this session unless it was written already. Call it on the UI thread before an action of an agent runs.</summary>
    public void EnsureBackedUp()
    {
        if (_isBackedUp)
            return;

        _isBackedUp = true;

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
        _session.Started -= HandleStarted;
        _session.Ended -= HandleEnded;
    }

    private void HandleStarted(object? sender, EventArgs e)
        => EnsureBackedUp();

    private void HandleEnded(object? sender, EventArgs e)
        => _isBackedUp = false;
}
