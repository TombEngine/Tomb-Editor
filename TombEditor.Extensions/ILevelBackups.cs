using System;

namespace TombEditor.Extensions;

/// <summary>
/// Tells of the automatic backups of the open level. A backup is no save: the level keeps its unsaved changes and its file.
/// </summary>
public interface ILevelBackups
{
    /// <summary>Raised on the UI thread after a backup was written.</summary>
    event Action<LevelBackup> Written;

    /// <summary>Raised on the UI thread after a backup could not be written, with the reason. The editor tells the user itself.</summary>
    event Action<string> Failed;
}

/// <summary>
/// An automatic backup of a level.
/// </summary>
/// <param name="FileName">The full path of the backup. The editor deletes old backups by itself, so an extension that needs one longer copies it.</param>
/// <param name="Time">When it was written.</param>
public sealed record LevelBackup(string FileName, DateTimeOffset Time);
