#nullable enable

using Nickelony.Toolkit.AtomicFiles;
using System;
using System.IO;
using System.Threading.Tasks;

namespace TombLib.Utils;

/// <summary>
/// Saves the files of the user from synchronous code. The old file stays whole until the new one is written completely, so an exception, a full disk or a crash in the middle of a save
/// loses nothing.
/// </summary>
public static class SafeFileWriter
{
    private static readonly AtomicFileWriter s_writer = new();

    /// <summary>Writes a file, or replaces it when it exists.</summary>
    /// <param name="path">The path of the file. Its folder must exist.</param>
    /// <param name="write">
    /// Writes the whole content to a stream that can seek but not read, and leaves the stream open. It runs on the thread of the caller.
    /// </param>
    /// <exception cref="IOException">The file cannot be written, for example because the disk is full or another program holds it.</exception>
    /// <exception cref="UnauthorizedAccessException">The file is read-only, or the rights to write into its folder are missing.</exception>
    /// <remarks>
    /// The content goes to a temporary file in the same folder, which then takes the place of the old file. The temporary file is gone after every failure, except when the program ends in
    /// the middle, or when it holds the only copy of the content; the message of the exception names it then. A symbolic link stays, and the file that it points at is replaced.
    /// Whatever <paramref name="write"/> throws reaches the caller as it is.
    /// </remarks>
    public static void Write(string path, Action<Stream> write)
    {
        string target = FileLink.Resolve(path);

        ThrowIfReadOnly(target);

        // The writer calls back before its first await and never resumes on the context of the caller, so waiting here blocks no window.
        s_writer.WriteStreamAsync(target, (stream, _) =>
        {
            write(stream);

            return Task.CompletedTask;
        }).GetAwaiter().GetResult().ThrowIfNotWritten(path);
    }

    // The replace takes the name and not the content of the old file, so not every file system refuses it for a read-only file.
    private static void ThrowIfReadOnly(string path)
    {
        var file = new FileInfo(path);

        if (file.Exists && file.IsReadOnly)
            throw new UnauthorizedAccessException("Access to the path '" + file.FullName + "' is denied, because the file is read-only.");
    }
}
