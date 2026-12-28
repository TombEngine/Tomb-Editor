using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using System.IO;
using System.Linq;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option with the path of a file or a folder.</summary>
/// <param name="option">The option.</param>
public sealed partial class FileOptionRow(FileOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private string _path = string.Empty;

    /// <inheritdoc />
    public override object Value { get => Path; set => Path = (string)value; }

    /// <summary>
    /// Writes the types of files as a dialog reads them.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <returns>The filter, which ends with all files unless a new file has to get one of the types.</returns>
    internal static string GetFilter(FileOption option)
    {
        var filters = option.Types.Select(static type => type.Title + "|" + string.Join(";", type.Extensions.Select(static extension => "*." + extension.TrimStart('.', '*'))));

        return string.Join("|", option.Kind is FileOptionKind.FileToSave && option.Types.Count > 0 ? filters : filters.Append("All files|*.*"));
    }

    [RelayCommand]
    private void Browse()
    {
        if (option.Kind is FileOptionKind.Folder)
        {
            var dialog = new OpenFolderDialog { Title = Title, InitialDirectory = FindFolder(Path) };

            if (dialog.ShowDialog() == true)
                Path = dialog.FolderName;

            return;
        }

        FileDialog files = option.Kind is FileOptionKind.FileToSave ? new SaveFileDialog { AddExtension = true } : new OpenFileDialog();

        files.Title = Title;
        files.Filter = GetFilter(option);
        files.InitialDirectory = FindFolder(System.IO.Path.GetDirectoryName(Path));

        // A dialog refuses to open with a name that cannot be one.
        if (System.IO.Path.GetFileName(Path) is { } name && name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0)
            files.FileName = name;

        if (files.ShowDialog() == true)
            Path = files.FileName;
    }

    private static string FindFolder(string? folder)
        => Directory.Exists(folder) ? System.IO.Path.GetFullPath(folder) : string.Empty;
}
