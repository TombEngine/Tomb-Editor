using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// Writes a backup copy of the document of a tool before an agent changes it, so that whatever the agent does to the document, the work of the user as it was can be restored.
/// </summary>
/// <remarks>
/// <para>
/// <b>Where.</b> Next to the file of the document. A document that has no file yet goes to the untitled folder of the tool, which is created when it is first needed.
/// </para>
/// <para>
/// <b>Name.</b> <c>&lt;name&gt;.agent-&lt;yyyyMMdd-HHmmss-fff&gt;.backup&lt;extension&gt;</c>, with the local time when the backup was written, for example
/// <c>Cellar.agent-20261220-153012-045.backup.prj2</c> (an untitled document is named <see cref="UntitledName"/>). A name that ends in <c>.backup</c> before the extension is a backup for
/// the tools that list the documents of a folder (TombIDE leaves such files out of the files of a level), and the <c>.agent-</c> part keeps these files apart from the timed backups of
/// the editor, so neither cleanup removes the files of the other.
/// </para>
/// <para>
/// <b>How many.</b> The backup just written and the newest <see cref="Keep"/> minus one of the other backups of the document stay. Writing one removes the older backups of the same
/// document and never another file: a file counts only when its whole name has the form above, with the name of the document and a valid time. The backup just written is never
/// removed, even when other backups carry a later time (the clock of the system was set back), so a session always has its backup. A write that fails removes the file at the path
/// that the writer was given and nothing else, so the writer writes straight to that path (no temporary file beside it). A backup that equals the newest one adds nothing and is not
/// kept, so sessions that change nothing never push out an older backup that differs.
/// </para>
/// </remarks>
public sealed partial class AgentSessionBackup
{
    /// <summary>The number of backups of a document that are kept when the caller gives none.</summary>
    public const int DefaultKeep = 5;

    /// <summary>The name of the backups of a document that has no file yet.</summary>
    public const string UntitledName = "Untitled";

    private const string Marker = ".agent-";
    private const string BackupSuffix = ".backup";
    private const string StampFormat = "yyyyMMdd-HHmmss-fff";

    private readonly TimeProvider _clock;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentSessionBackup"/> class.
    /// </summary>
    /// <param name="extension">The extension of the files that the writer of the tool makes, with its dot, for example <c>.prj2</c>.</param>
    /// <param name="untitledFolder">The full path of the folder for the backups of a document that has no file.</param>
    /// <param name="keep">The number of backups of a document to keep, at least one.</param>
    /// <param name="clock">The clock that the names take their time from, or <see langword="null"/> for the clock of the system.</param>
    /// <param name="logger">Receives the old backups that could not be removed, or <see langword="null"/> to log nowhere.</param>
    /// <exception cref="ArgumentException">The extension does not start with a dot, or the untitled folder is not a full path.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="keep"/> is less than one.</exception>
    public AgentSessionBackup(string extension, string untitledFolder, int keep = DefaultKeep, TimeProvider? clock = null, ILogger? logger = null)
    {
        if (extension.Length < 2 || extension[0] != '.')
            throw new ArgumentException("The extension starts with a dot, for example \".prj2\": \"" + extension + "\".", nameof(extension));

        if (!Path.IsPathFullyQualified(untitledFolder))
            throw new ArgumentException("The untitled folder must be a full path: \"" + untitledFolder + "\".", nameof(untitledFolder));

        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);

        Extension = extension;
        UntitledFolder = untitledFolder;
        Keep = keep;
        _clock = clock ?? TimeProvider.System;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Gets the extension of the backups, with its dot.</summary>
    public string Extension { get; }

    /// <summary>Gets the full path of the folder for the backups of a document that has no file.</summary>
    public string UntitledFolder { get; }

    /// <summary>Gets the number of backups of a document that are kept.</summary>
    public int Keep { get; }

    /// <summary>
    /// Lists the backups of a document, the newest first.
    /// </summary>
    /// <param name="documentPath">The full path of the file of the document, or <see langword="null"/> for a document that has no file.</param>
    /// <returns>The full paths; empty when there are none or the folder does not exist.</returns>
    public IReadOnlyList<string> List(string? documentPath)
    {
        string folder = GetFolder(documentPath);

        if (!Directory.Exists(folder))
            return [];

        string prefix = GetBaseName(documentPath) + Marker;

        return
        [
            .. Directory.EnumerateFiles(folder, "*" + BackupSuffix + Extension)
                .Select(path => (Path: path, Time: ReadTime(Path.GetFileName(path), prefix, BackupSuffix + Extension)))
                .Where(static backup => backup.Time is not null)
                .OrderByDescending(static backup => backup.Time)
                .ThenByDescending(static backup => backup.Path, StringComparer.Ordinal)
                .Select(static backup => backup.Path)
        ];
    }

    /// <summary>
    /// Writes a new backup of a document and removes its other backups beyond <see cref="Keep"/> minus one, the oldest first; the new backup always stays. When the newest backup that is there
    /// has the same content, it stands for the new one and nothing changes.
    /// </summary>
    /// <param name="documentPath">The full path of the file of the document, or <see langword="null"/> for a document that has no file.</param>
    /// <param name="write">Writes the document to the full path that it is given, and to no other file.</param>
    /// <returns>The full path of the backup: the new one, or the newest one that was there when it has the same content.</returns>
    /// <exception cref="ArgumentException"><paramref name="documentPath"/> is not a full path.</exception>
    /// <exception cref="InvalidOperationException">The writer returned without writing the file.</exception>
    /// <remarks>
    /// Whatever the writer throws is thrown again after the file it may have started is removed; the older backups stay. A started file that cannot be removed is logged, and the
    /// exception of the writer is the one thrown. An older backup that cannot be removed (a file in use) is logged and stays until a later backup removes it.
    /// </remarks>
    public string Write(string? documentPath, Action<string> write)
    {
        string folder = GetFolder(documentPath);

        if (documentPath is null)
            _ = Directory.CreateDirectory(folder);

        string? newest = List(documentPath).FirstOrDefault();
        string path = GetFreePath(folder, GetBaseName(documentPath) + Marker);

        try
        {
            write(path);
        }
        catch
        {
            DeleteStarted(path);
            throw;
        }

        if (!File.Exists(path))
            throw new InvalidOperationException("The writer of the backup returned without writing \"" + path + "\".");

        if (newest is not null && HaveSameContent(newest, path))
        {
            DeleteStarted(path);

            return newest;
        }

        RemoveOld(documentPath, path);

        return path;
    }

    // An older backup that cannot be read (a file in use) does not count as equal, so the new one stays.
    private static bool HaveSameContent(string older, string written)
    {
        try
        {
            using FileStream first = File.OpenRead(older);
            using FileStream second = File.OpenRead(written);

            if (first.Length != second.Length)
                return false;

            byte[] firstPart = new byte[81920];
            byte[] secondPart = new byte[firstPart.Length];

            while (true)
            {
                int count = first.ReadAtLeast(firstPart, firstPart.Length, throwOnEndOfStream: false);
                int otherCount = second.ReadAtLeast(secondPart, secondPart.Length, throwOnEndOfStream: false);

                if (!firstPart.AsSpan(0, count).SequenceEqual(secondPart.AsSpan(0, otherCount)))
                    return false;

                if (count == 0)
                    return true;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // The time of a backup from its name, or null when the name is not the name of a backup of the document.
    private static DateTime? ReadTime(string fileName, string prefix, string suffix)
    {
        if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;

        string rest = fileName[prefix.Length..];
        int end = rest.IndexOf('.');

        if (end != StampFormat.Length || !rest[end..].Equals(suffix, StringComparison.OrdinalIgnoreCase))
            return null;

        return DateTime.TryParseExact(rest[..end], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime time) ? time : null;
    }

    private string GetFolder(string? documentPath)
    {
        if (documentPath is null)
            return UntitledFolder;

        if (!Path.IsPathFullyQualified(documentPath))
            throw new ArgumentException("The document must be named by a full path: \"" + documentPath + "\".", nameof(documentPath));

        return Path.GetDirectoryName(Path.GetFullPath(documentPath)) ?? throw new ArgumentException("The document has no folder: \"" + documentPath + "\".", nameof(documentPath));
    }

    private static string GetBaseName(string? documentPath)
        => documentPath is null ? UntitledName : Path.GetFileNameWithoutExtension(documentPath);

    // Two backups in one millisecond (two sessions that start at once) get the next free millisecond, so a backup never replaces another.
    private string GetFreePath(string folder, string prefix)
    {
        DateTime time = _clock.GetLocalNow().DateTime;

        while (true)
        {
            string path = Path.Combine(folder, prefix + time.ToString(StampFormat, CultureInfo.InvariantCulture) + BackupSuffix + Extension);

            if (!File.Exists(path))
                return path;

            time = time.AddMilliseconds(1.0);
        }
    }

    // The file of a writer that failed, or of a backup that adds nothing; a failure to remove it is logged so that the exception of the writer is the one the caller sees.
    private void DeleteStarted(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogStartedNotRemoved(_logger, path, exception);
        }
    }

    // The other backups beyond Keep - 1 by time; the backup just written is never one of them, whatever its time says.
    private void RemoveOld(string? documentPath, string written)
    {
        IEnumerable<string> others = List(documentPath).Where(old => !string.Equals(old, written, StringComparison.Ordinal));

        foreach (string old in others.Skip(Keep - 1))
        {
            try
            {
                File.Delete(old);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                LogNotRemoved(_logger, old, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An old agent session backup could not be removed and stays until a later backup removes it: {Path}")]
    private static partial void LogNotRemoved(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The file of an agent session backup that failed or was not needed could not be removed: {Path}")]
    private static partial void LogStartedNotRemoved(ILogger logger, string path, Exception exception);
}
