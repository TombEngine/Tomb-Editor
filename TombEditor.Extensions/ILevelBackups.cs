using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Tells of the automatic backups of the open level, and writes copies of it. Neither is a save: the level keeps its unsaved changes and its file.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
public interface ILevelBackups
{
    /// <summary>Raised on the UI thread after a backup was written.</summary>
    event Func<LevelBackup, Task> Written;

    /// <summary>Raised on the UI thread after a backup could not be written. The editor tells the user itself.</summary>
    event Func<LevelBackupFailure, Task> Failed;

    /// <summary>
    /// Writes a copy of the open level as it is now, with the changes that were not saved, to another file. Nothing else changes: the level keeps its file, its unsaved changes and its undo list, and the copy does not join the recent
    /// files. It is no automatic backup, so <see cref="Written"/> does not tell of it, and the editor does not delete it unless it lies beside the level under a name like theirs.
    /// </summary>
    /// <param name="path">
    /// The full path of the copy, which ends with <c>.prj2</c>. Its folder must exist. The file of the level itself is always refused.
    /// </param>
    /// <param name="replaces">Whether to write over another file that is there. The old one stays whole when the copy cannot be written.</param>
    /// <param name="cancellationToken">Cancels a copy that waits for the UI thread. One that has begun is written to the end.</param>
    /// <returns>
    /// Whether the copy was written. It is refused while a window blocks the editor, such as that of a build, while the user drags something, while a file of the level is loaded again, in the work before a build, and for a level of a newer version of the editor, whose data would be
    /// incomplete.
    /// </returns>
    /// <exception cref="OperationCanceledException">The copy was canceled, or the editor has ended.</exception>
    /// <remarks>
    /// The copy uses the same wads, textures and other files as the level, also in another folder: a path that is stored relative to the level is written for the folder of the copy, as with "Save level as...". Only when that folder has
    /// a file of its own at the same relative place, the copy uses that one, so a copy into a copy of the whole folder belongs to it.
    /// </remarks>
    /// <example>
    /// A copy with the date in a folder beside the level, before an edit of many rooms:
    /// <code>
    /// string folder = Path.Combine(Path.GetDirectoryName(level.FileName)!, "Snapshots");
    ///
    /// Directory.CreateDirectory(folder);
    ///
    /// LevelCopyOutcome copy = await backups.WriteCopyAsync(Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}.prj2"));
    ///
    /// if (copy.Kind is OutcomeKind.Done)
    ///     await edits.ApplyAsync(edit);
    /// </code>
    /// </example>
    Task<LevelCopyOutcome> WriteCopyAsync(string path, bool replaces = false, CancellationToken cancellationToken = default);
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

/// <summary>
/// What became of a copy of the level.
/// </summary>
/// <param name="Kind"><see cref="OutcomeKind.Done"/> when the copy was written, or <see cref="OutcomeKind.Refused"/>.</param>
public sealed record LevelCopyOutcome(OutcomeKind Kind) : Outcome(Kind);
