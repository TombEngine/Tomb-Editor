#nullable enable

using Nickelony.Toolkit.Commands;
using System.IO;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The checks that the commands which load or remove level resources (textures, models, wads and sound catalogs) share: where a file that an agent names lies, and whether a change of the
/// resources may start.
/// </summary>
internal static class CommandResources
{
    /// <summary>
    /// Gives the full path of a file that an agent names: a full path as it is, or a path relative to the folder of a saved level. A path that is rooted but not full (<c>C:tex.png</c>
    /// or <c>\tex.png</c> on Windows) is refused, because it would depend on the current folder of the editor.
    /// </summary>
    /// <param name="settings">The settings of the level, for the folder of its file.</param>
    /// <param name="path">The path that the agent gave.</param>
    /// <returns>The full path of a file that exists.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is empty, rooted but not full, relative while the level is not saved, or names no file.</exception>
    public static string FullPathOf(LevelSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new CommandInvalidArgumentsException("A path is empty.");

        string fullPath;

        if (Path.IsPathFullyQualified(path))
            fullPath = Path.GetFullPath(path);
        else if (Path.IsPathRooted(path))
            throw new CommandInvalidArgumentsException($"The path '{path}' depends on the current drive or folder of the editor; give a full path, or a path relative to the folder of the level.");
        else if (!string.IsNullOrEmpty(settings.LevelFilePath))
            fullPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(settings.LevelFilePath) ?? string.Empty, path));
        else
            throw new CommandInvalidArgumentsException($"The path '{path}' is relative and the level is not saved yet; give a full path.");

        if (!File.Exists(fullPath))
            throw new CommandInvalidArgumentsException($"No file is at '{fullPath}'.");

        return fullPath;
    }

    /// <summary>
    /// Refuses a change of the level resources while another one still runs in the background, because the late undo step of that change would land on top of this one.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <exception cref="CommandRefusedException">A resource is still being reloaded.</exception>
    public static void EnsureNoChangePending(Editor editor)
        => EnsureNoChangePending(editor.UndoManager);

    /// <summary>
    /// Refuses a change of the level resources while another one still runs in the background, because the late undo step of that change would land on top of this one.
    /// </summary>
    /// <param name="history">The undo history of the level.</param>
    /// <exception cref="CommandRefusedException">A resource is still being reloaded.</exception>
    public static void EnsureNoChangePending(EditorUndoManager history)
    {
        if (!history.EnsureNoResourceChangePending())
            throw new CommandRefusedException("A level resource is still being reloaded; try again when it finishes.", PopupType.Info);
    }
}
