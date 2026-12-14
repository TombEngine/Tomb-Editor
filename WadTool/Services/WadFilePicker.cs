#nullable enable

using Microsoft.Win32;
using System.IO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;

namespace WadTool.Services;

/// <summary>The file dialogs that ask for a wad to open and for the file to save a wad to, as the operations of <see cref="WadActions"/> always opened them.</summary>
public static class WadFilePicker
{
    /// <summary>Asks for a wad to open.</summary>
    /// <param name="owner">The owner of the dialog.</param>
    /// <param name="previousPath">The file that the wad of that kind has now, or <see langword="null"/>; the dialog starts there.</param>
    /// <param name="destination"><see langword="true"/> for the destination wad, <see langword="false"/> for the source wad (it names the dialog).</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    public static string? PickWadToOpen(IWindowOwner owner, string? previousPath, bool destination)
    {
        var dialog = new OpenFileDialog();

        if (!string.IsNullOrWhiteSpace(previousPath))
        {
            try
            {
                dialog.InitialDirectory = Path.GetDirectoryName(previousPath);
                dialog.FileName = Path.GetFileName(previousPath);
            }
            catch
            {
                // ignored
            }
        }

        dialog.Filter = Wad2.FileExtensions.GetFilter();
        dialog.Title = "Open " + (destination ? "destination" : "source") + " WAD - Wad2 - Level";

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    /// <summary>Asks for the file to save a wad to.</summary>
    /// <param name="owner">The owner of the dialog.</param>
    /// <param name="currentPath">The file that the wad has now, or <see langword="null"/>; the dialog starts there.</param>
    /// <returns>The file, or <see langword="null"/> when the user cancels.</returns>
    public static string? PickWadToSave(IWindowOwner owner, string? currentPath)
    {
        var dialog = new SaveFileDialog();

        if (!string.IsNullOrWhiteSpace(currentPath))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(currentPath);
            dialog.FileName = Path.GetFileName(currentPath);
        }

        dialog.Filter = Wad2Writer.FileFormats.GetFilter();
        dialog.Title = "Save Wad2";
        dialog.AddExtension = true;

        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }
}
