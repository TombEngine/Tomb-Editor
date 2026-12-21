namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the editor, on the UI thread, after a file that the settings of the level of the current level session reference changed on disk and was loaded
/// again, while the settings ask for files to be reloaded (<see cref="Settings.GeneralSettings.ReloadFilesAutomaticallyWhenChanged"/>). The watcher of a session that ended
/// sends nothing.
/// </summary>
/// <param name="Kind">The kind of file that was loaded again.</param>
public sealed record LevelFileReloadedMessage(LevelFileKind Kind);
