#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Text;

namespace TombLib.AgentNotes;

/// <summary>
/// The file with the notes of a builder for AI agents: a Markdown file beside the level file, for one level, and a file of the same name beside the project file, for the whole project.
/// </summary>
public static class AgentNotesFile
{
    /// <summary>The name of the file, which many AI agents read by themselves in the folder that they work in.</summary>
    public const string FileName = "AGENTS.md";

    /// <summary>The number of characters that an answer to an agent holds at most.</summary>
    public const int MaxAnswerLength = 16000;

    /// <summary>The size in bytes above which a file is not read at all: no builder writes that much.</summary>
    public const int MaxFileSize = 1024 * 1024;

    private const string ProjectFiles = "*.trproj";

    private static readonly UTF8Encoding s_strictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Gets the path of the notes that belong to a level file or a project file.
    /// </summary>
    /// <param name="ownerFile">The level file or the project file; empty for a level that was never saved.</param>
    /// <returns>The full path, whether or not the file exists, or <see langword="null"/> when the level or the project has no folder.</returns>
    public static string? PathBeside(string? ownerFile)
    {
        if (string.IsNullOrEmpty(ownerFile) || !Path.IsPathRooted(ownerFile))
            return null;

        string? folder = Path.GetDirectoryName(ownerFile);

        return Directory.Exists(folder) ? Path.Combine(Path.GetFullPath(folder), FileName) : null;
    }

    /// <summary>
    /// Finds the TombIDE project that a level belongs to, by the game directory of the level. A project has its game in the folder of its project file or directly under it, so only these
    /// two places are looked at.
    /// </summary>
    /// <param name="gameDirectory">The full path of the game directory of the level.</param>
    /// <returns>The path of the project file, or <see langword="null"/> when there is none.</returns>
    public static string? FindProjectFile(string? gameDirectory)
    {
        if (string.IsNullOrEmpty(gameDirectory) || !Path.IsPathRooted(gameDirectory))
            return null;

        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameDirectory));

        return FirstFile(folder, ProjectFiles) ?? FirstFile(Path.GetDirectoryName(folder), ProjectFiles);
    }

    /// <summary>
    /// Reads the notes for an answer to an agent. A file that is missing or cannot be read is part of the answer.
    /// </summary>
    /// <param name="path">The path of the notes.</param>
    /// <returns>The notes, at most <see cref="MaxAnswerLength"/> characters of them.</returns>
    public static AgentNotesText Read(string path)
    {
        try
        {
            byte[]? content = ReadContent(path);
            string text = Decode(content);
            string shown = Cut(text);

            return new AgentNotesText(path, content is not null, shown, shown.Length < text.Length, null);
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            return new AgentNotesText(path, true, string.Empty, false, exception.Message);
        }
    }

    /// <summary>
    /// Finds the first file of a folder that fits a pattern.
    /// </summary>
    /// <param name="folder">The folder, or <see langword="null"/>.</param>
    /// <param name="pattern">The pattern of the file name.</param>
    /// <param name="except">Tells which files do not count, or <see langword="null"/> when every file does.</param>
    /// <returns>The path of the file, or <see langword="null"/> when there is none or the folder cannot be read.</returns>
    internal static string? FirstFile(string? folder, string pattern, Func<string, bool>? except = null)
    {
        if (!Directory.Exists(folder))
            return null;

        try
        {
            return Directory.EnumerateFiles(folder, pattern).Where(file => except?.Invoke(file) != true).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }
        catch (Exception exception) when (IsFileProblem(exception))
        {
            return null;
        }
    }

    /// <summary>Finds the project file of a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The path of the project file, or <see langword="null"/> when there is none.</returns>
    internal static string? FindProjectIn(string? folder)
        => FirstFile(folder, ProjectFiles);

    /// <summary>Reads the bytes of the file.</summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The bytes, or <see langword="null"/> when there is no file.</returns>
    /// <exception cref="IOException">The file cannot be read, or it is larger than <see cref="MaxFileSize"/>.</exception>
    internal static byte[]? ReadContent(string path)
    {
        var file = new FileInfo(path);

        if (!file.Exists)
            return null;

        if (file.Length > MaxFileSize)
            throw new IOException($"{FileName} is larger than {MaxFileSize / 1024} KB.");

        try
        {
            return File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Reads the text of the bytes: UTF-8 or UTF-16 with a mark, UTF-8 without one, or else one character for each byte.</summary>
    /// <param name="content">The bytes, or <see langword="null"/>.</param>
    /// <returns>The text, empty for no bytes.</returns>
    internal static string Decode(byte[]? content)
    {
        if (content is null)
            return string.Empty;

        try
        {
            using var reader = new StreamReader(new MemoryStream(content), s_strictUtf8, detectEncodingFromByteOrderMarks: true);

            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content);
        }
    }

    /// <summary>Tells whether an exception is a problem of the disk or of the rights, and no fault of the program.</summary>
    /// <param name="exception">The exception.</param>
    /// <returns><see langword="true"/> for a problem of the disk or of the rights.</returns>
    internal static bool IsFileProblem(Exception exception)
        => exception is IOException or UnauthorizedAccessException;

    // The text ends with a whole line where it has one.
    private static string Cut(string text)
    {
        if (text.Length <= MaxAnswerLength)
            return text;

        int end = text.LastIndexOf('\n', MaxAnswerLength - 1) + 1;

        if (end == 0)
            end = char.IsHighSurrogate(text[MaxAnswerLength - 1]) ? MaxAnswerLength - 1 : MaxAnswerLength;

        return text[..end];
    }
}
