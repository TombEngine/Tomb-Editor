using System;
using System.IO;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The checks of the file paths that the commands of an agent take. An agent names a file by its full path, never by a path relative to a current folder that it cannot see, and a
/// command replaces an existing file only when the agent says so. A path that fails a check ends the run as invalid arguments, with a message that says what to give instead.
/// </summary>
public static class AgentFilePaths
{
    /// <summary>Checks that a path is a full path to a file that exists.</summary>
    /// <param name="path">The path that the agent gave.</param>
    /// <param name="what">What the file is, for the message, for example <c>level file</c>.</param>
    /// <param name="extension">The extension that the file must have, with its dot, or <see langword="null"/> for any.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is empty or relative, has another extension, or names no file.</exception>
    public static string RequireExistingFile(string? path, string what, string? extension = null)
    {
        string fullPath = RequireFullPath(path, what, extension);

        if (!File.Exists(fullPath))
            throw new CommandInvalidArgumentsException("The " + what + " does not exist: \"" + fullPath + "\".");

        return fullPath;
    }

    /// <summary>Checks that a path is a full path to a file in a folder that exists, which a command can write.</summary>
    /// <param name="path">The path that the agent gave.</param>
    /// <param name="what">What the file is, for the message, for example <c>level file</c>.</param>
    /// <param name="extension">The extension that the file must have, with its dot, or <see langword="null"/> for any.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is empty or relative, has another extension, or its folder does not exist.</exception>
    public static string RequireWritablePath(string? path, string what, string? extension = null)
    {
        string fullPath = RequireFullPath(path, what, extension);

        if (Path.GetDirectoryName(fullPath) is not { Length: > 0 } folder || !Directory.Exists(folder))
            throw new CommandInvalidArgumentsException("The folder of the " + what + " does not exist: \"" + fullPath + "\".");

        return fullPath;
    }

    /// <summary>Checks that a path is a full path to a folder that exists.</summary>
    /// <param name="path">The path that the agent gave.</param>
    /// <param name="what">What the folder is, for the message, for example <c>sample folder</c>.</param>
    /// <returns>The full path.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is empty or relative, or names no folder.</exception>
    public static string RequireExistingFolder(string? path, string what)
    {
        string fullPath = RequireFullPath(path, what, extension: null);

        if (!Directory.Exists(fullPath))
            throw new CommandInvalidArgumentsException("The " + what + " does not exist: \"" + fullPath + "\".");

        return fullPath;
    }

    /// <summary>Checks that a file may be written: it does not exist, or the agent said to replace it.</summary>
    /// <param name="fullPath">The full path.</param>
    /// <param name="overwrite">Whether an existing file may be replaced, the argument <c>overwrite</c> of the command.</param>
    /// <exception cref="CommandInvalidArgumentsException">The file exists and may not be replaced.</exception>
    public static void RequireFreeOrOverwrite(string fullPath, bool overwrite)
    {
        if (!overwrite && File.Exists(fullPath))
            throw new CommandInvalidArgumentsException("The file already exists: \"" + fullPath + "\". Give overwrite to replace it.");
    }

    /// <summary>Tells whether two full paths name the same file, in the way the file system of the platform compares names.</summary>
    /// <param name="first">The first full path, or <see langword="null"/>.</param>
    /// <param name="second">The second full path, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are given and name the same file.</returns>
    public static bool AreSameFile(string? first, string? second)
    {
        if (first is null || second is null)
            return false;

        StringComparison comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
    }

    private static string RequireFullPath(string? path, string what, string? extension)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new CommandInvalidArgumentsException("The path of the " + what + " is required.");

        if (!Path.IsPathFullyQualified(path))
            throw new CommandInvalidArgumentsException("The path of the " + what + " must be a full path: \"" + path + "\".");

        string fullPath = Path.GetFullPath(path);

        if (extension is not null && !string.Equals(Path.GetExtension(fullPath), extension, StringComparison.OrdinalIgnoreCase))
            throw new CommandInvalidArgumentsException("The " + what + " must have the extension " + extension + ": \"" + fullPath + "\".");

        return fullPath;
    }
}
