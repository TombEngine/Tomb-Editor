using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Shows the dialogs of Windows for a file or a folder that an extension needs.
/// </summary>
internal static class FileDialogs
{
    /// <summary>
    /// Lets the user pick a file or a folder.
    /// </summary>
    /// <param name="title">The title of the dialog.</param>
    /// <param name="kind">What the user picks.</param>
    /// <param name="types">The types of files that the dialog offers, or none for all files.</param>
    /// <param name="path">The path where the dialog begins, which can be anything that a user can type.</param>
    /// <param name="owner">The window that the dialog belongs to, or <see langword="null"/> for the active one.</param>
    /// <returns>The full path, or <see langword="null"/> when the user picked none.</returns>
    public static string? Pick(string title, FileOptionKind kind, IReadOnlyList<FileType> types, string path, Window? owner = null)
    {
        if (kind is FileOptionKind.Folder)
        {
            var dialog = new OpenFolderDialog { Title = title, InitialDirectory = FindFolder(path) };

            return Show(dialog, owner) ? dialog.FolderName : null;
        }

        FileDialog files = kind is FileOptionKind.FileToSave ? new SaveFileDialog { AddExtension = true } : new OpenFileDialog();
        bool isFolder = Directory.Exists(path);

        files.Title = title;
        files.Filter = GetFilter(kind, types);
        files.InitialDirectory = FindFolder(isFolder ? path : Path.GetDirectoryName(path));

        // A dialog refuses to open with a name that cannot be one.
        if (!isFolder && Path.GetFileName(path) is { } name && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            files.FileName = name;

        return Show(files, owner) ? files.FileName : null;
    }

    /// <summary>
    /// Writes the types of files as a dialog reads them.
    /// </summary>
    /// <param name="kind">What the user picks.</param>
    /// <param name="types">The types.</param>
    /// <returns>The filter, which ends with all files unless a new file has to get one of the types.</returns>
    public static string GetFilter(FileOptionKind kind, IReadOnlyList<FileType> types)
    {
        var filters = types.Select(static type => type.Title + "|" + string.Join(";", type.Extensions.Select(static extension => "*." + extension.TrimStart('.', '*'))));

        return string.Join("|", kind is FileOptionKind.FileToSave && types.Count > 0 ? filters : filters.Append("All files|*.*"));
    }

    private static bool Show(CommonDialog dialog, Window? owner)
        => (owner is { IsVisible: true } ? dialog.ShowDialog(owner) : dialog.ShowDialog()) == true;

    private static string FindFolder(string? folder)
        => Directory.Exists(folder) ? Path.GetFullPath(folder) : string.Empty;
}
