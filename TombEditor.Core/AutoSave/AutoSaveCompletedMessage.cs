using System;

namespace TombEditor.AutoSave;

/// <summary>
/// Sent on the messenger of the program, on the UI thread, after the autosave wrote a backup of the level or failed to.
/// </summary>
/// <param name="FileName">The full path of the backup, or an empty text when the backup failed.</param>
/// <param name="Time">When the backup was written, or when it failed.</param>
/// <param name="Error">Why the backup failed, or <see langword="null"/> when it was written.</param>
public sealed record AutoSaveCompletedMessage(string FileName, DateTime Time, Exception? Error);
