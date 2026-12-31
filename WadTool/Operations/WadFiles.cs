#nullable enable

using System;
using System.IO;
using TombLib.IO;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// Reads and writes wad files without a dialog: the cores of the commands that open and save a wad with a path, which report a failure by an exception instead of a message.
/// </summary>
internal static class WadFiles
{
    /// <summary>The extension of the files that WadTool saves.</summary>
    public const string Wad2Extension = ".wad2";

    /// <summary>Reads a wad2, a legacy wad or a level of the classic games, without asking anything.</summary>
    /// <param name="fullPath">The file.</param>
    /// <param name="allowTrngDecryption">Whether an encrypted level of TRNG may be decrypted, as the options say.</param>
    /// <returns>The wad. A wad2 has its file name; a converted legacy file has none, so its first save needs a path.</returns>
    /// <exception cref="InvalidOperationException">The file could not be read; the message says why.</exception>
    public static Wad2 Load(string fullPath, bool allowTrngDecryption)
    {
        try
        {
            // A missing texture of a legacy file is logged by the silent reporter instead of asking for its path.
            return Wad2.ImportFromFile(fullPath, true, new ProgressReporterSimple(), allowTrngDecryption);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The file could not be read: " + exception.Message, exception);
        }
    }

    /// <summary>Gets whether a file is a wad2, which keeps its file name when it is opened.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="true"/> for a wad2.</returns>
    public static bool IsWad2(string path)
        => string.Equals(Path.GetExtension(path), Wad2Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes a wad to a wad2 file and stamps it with the time of the save.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="fullPath">The file.</param>
    /// <exception cref="InvalidOperationException">The file could not be written; the message says why.</exception>
    public static void Save(Wad2 wad, string fullPath)
    {
        try
        {
            Write(wad, fullPath);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidOperationException("The wad could not be saved to \"" + fullPath + "\": " + exception.Message, exception);
        }
    }

    /// <summary>Writes a wad to a wad2 file and stamps it with the time of the save, and lets the exceptions of the writer through.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="path">The file.</param>
    public static void Write(Wad2 wad, string path)
    {
        wad.Timestamp = DateTime.Now;
        Wad2Writer.SaveToFile(wad, path);
        wad.KnownFile = DiskFileStamp.Read(path);
    }
}
