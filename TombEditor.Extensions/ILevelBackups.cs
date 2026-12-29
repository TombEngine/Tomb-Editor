using System;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// Tells of the automatic backups of the open level. A backup is no save: the level keeps its unsaved changes and its file.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
public interface ILevelBackups
{
    /// <summary>Raised on the UI thread after a backup was written.</summary>
    event Func<LevelBackup, Task> Written;

    /// <summary>Raised on the UI thread after a backup could not be written. The editor tells the user itself.</summary>
    event Func<LevelBackupFailure, Task> Failed;
}

/// <summary>
/// An automatic backup of a level.
/// </summary>
/// <param name="FileName">The full path of the backup. The editor deletes old backups by itself, so an extension that needs one longer copies it.</param>
/// <param name="Time">When it was written.</param>
public sealed record LevelBackup(string FileName, DateTimeOffset Time);

/// <summary>
/// An automatic backup that could not be written.
/// </summary>
/// <param name="Reason">Why, as a text for the user.</param>
public sealed record LevelBackupFailure(string Reason);
