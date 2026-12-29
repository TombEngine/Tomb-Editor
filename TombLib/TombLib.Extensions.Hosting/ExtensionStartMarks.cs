using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Notices that the program ended in the middle of the start of an extension, and keeps that extension from starting until the user tries it again or its version changes.
/// </summary>
/// <remarks>
/// <para>
/// An exception of an extension is caught, but code can also end the process, by a fault in a native library for example, and the program would then end like that with each start. So while the extensions start, a file (the mark)
/// has the id of the one that starts now. The program holds the file open and empties it when all have started. A file with an id that nobody holds is of a program that has ended there.
/// </para>
/// <para>
/// Each run of a program has a mark of its own, so several of them side by side do not take each other for ended. A power cut after the start finds an empty file on the disk.
/// The marks are in a folder beside the extensions (<c>.starts</c>), apart for each program, because an extension can fail in one of them alone.
/// </para>
/// </remarks>
/// <param name="environment">The program.</param>
/// <param name="logger">Takes what cannot be written. The extensions start all the same.</param>
public sealed class ExtensionStartMarks(ExtensionEnvironment environment, ILogger<ExtensionStartMarks>? logger = null)
{
    private const string MarkEnding = ".mark";
    private const string BlockEnding = ".blocked";

    private readonly string _folder = Path.Combine(environment.Folder, ".starts", environment.ProgramId);

    /// <summary>
    /// Looks for programs that have ended while an extension started, and blocks those extensions. The program calls it once, before it starts its own.
    /// </summary>
    /// <returns>The ids of the extensions that are blocked since this call.</returns>
    public IReadOnlyList<string> BlockCrashed()
    {
        if (!Directory.Exists(_folder))
            return [];

        var crashed = new List<string>();

        foreach (string file in Directory.GetFiles(_folder, "*" + MarkEnding))
        {
            try
            {
                if (ReadIfLeft(file) is not { } mark)
                    continue;

                // The first line is the id, and the second one the version.
                if (mark.Split('\n') is [var id, var version] && ExtensionManifestReader.IsValidId(id))
                {
                    File.WriteAllText(GetBlock(id), version);
                    crashed.Add(id);
                    logger?.LogError("The program ended while the extension {Id} {Version} started. It is not started any more until the user tries it again.", id, version);
                }

                File.Delete(file);
            }
            catch (Exception exception) when (IsOfDisk(exception))
            {
                logger?.LogWarning(exception, "The mark {File} could not be read.", file);
            }
        }

        return crashed;
    }

    /// <summary>
    /// Begins to watch the starts of the extensions of this run.
    /// </summary>
    /// <returns>The mark, which is disposed when all have started.</returns>
    internal StartMark Begin()
        => new(_folder, logger);

    /// <summary>
    /// Adds to an extension that it is blocked.
    /// </summary>
    /// <param name="extension">The extension as it was found.</param>
    /// <returns>The extension.</returns>
    internal FoundExtension AddBlock(FoundExtension extension)
        => extension is { Problem: null, Manifest: { } manifest } && IsBlocked(manifest)
            ? extension with { IsBlocked = true, Problem = $"{environment.ProgramName} ended while the extension started the last time." }
            : extension;

    /// <summary>
    /// Has the next start try an extension again.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <exception cref="IOException">The note cannot be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The note cannot be deleted.</exception>
    public void Unblock(FoundExtension extension)
    {
        if (extension.Manifest is { } manifest)
            File.Delete(GetBlock(manifest.Id));
    }

    // Another version can have repaired it.
    private bool IsBlocked(ExtensionManifest manifest)
    {
        try
        {
            return File.Exists(GetBlock(manifest.Id)) && File.ReadAllText(GetBlock(manifest.Id)) == manifest.Version;
        }
        catch (Exception exception) when (IsOfDisk(exception))
        {
            return false;
        }
    }

    // Case does not count in an id, and it does in the file names of some systems.
    private string GetBlock(string id)
        => Path.Combine(_folder, id.ToLowerInvariant() + BlockEnding);

    // A program that runs keeps its mark from being opened, also for reading.
    private static string? ReadIfLeft(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static bool IsOfDisk(Exception exception)
        => exception is IOException or UnauthorizedAccessException;

    /// <summary>
    /// The mark of this run. A mark that cannot be written keeps no extension from starting.
    /// </summary>
    /// <param name="folder">The full path of the folder of the marks. It is made for the first extension that starts.</param>
    /// <param name="logger">Takes what cannot be written.</param>
    internal sealed class StartMark(string folder, ILogger? logger) : IDisposable
    {
        private FileStream? _file;

        /// <summary>
        /// Names the extension that starts now. The system writes it even when the process ends at once; a power cut in the middle is no fault of the extension and may lose it.
        /// </summary>
        /// <param name="manifest">What the description file of the extension says.</param>
        public void Set(ExtensionManifest manifest)
            => Try(() =>
            {
                if (_file is null)
                {
                    Directory.CreateDirectory(folder);
                    _file = new FileStream(Path.Combine(folder, Guid.NewGuid().ToString("N") + MarkEnding), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                }

                Write(_file, $"{manifest.Id}\n{manifest.Version}");
                _file.Flush();
            });

        /// <summary>Names no extension until the next <see cref="Set"/>, because the one that starts now is not watched.</summary>
        public void Clear()
            => Try(() =>
            {
                if (_file is null)
                    return;

                Write(_file, string.Empty);
                _file.Flush();
            });

        /// <inheritdoc />
        public void Dispose()
        {
            if (_file is not { } file)
                return;

            // An empty mark that stays is deleted with the next start.
            Try(() =>
            {
                Write(file, string.Empty);
                file.Flush(flushToDisk: true);
            });
            file.Dispose();
            Try(() => File.Delete(file.Name));
        }

        private static void Write(FileStream file, string text)
        {
            file.SetLength(0);
            file.Write(Encoding.UTF8.GetBytes(text));
        }

        private void Try(Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception) when (IsOfDisk(exception))
            {
                logger?.LogWarning(exception, "The start of the extensions is not watched.");
            }
        }
    }
}
