#nullable enable

using System;
using System.Windows.Forms;
using TombLib.Services;
using WpfBrowseFolderDialog = TombLib.WPF.Services.BrowseFolderDialog;

namespace TombLib.Utils;

/// <summary>
/// WinForms adapter of the native folder picker. The picker itself is <see cref="WpfBrowseFolderDialog"/>.
/// </summary>
public class BrowseFolderDialog : IDisposable
{
    private readonly WpfBrowseFolderDialog _dialog = new();

    /// <summary>
    /// Dialog title.
    /// </summary>
    public string Title
    {
        get => _dialog.Title;
        set => _dialog.Title = value;
    }

    /// <summary>
    /// Folder in which the dialog opens.
    /// </summary>
    public string? InitialFolder
    {
        get => _dialog.InitialFolder;
        set => _dialog.InitialFolder = value;
    }

    /// <summary>
    /// Folder in which the dialog opens if there is no recent directory available.
    /// </summary>
    public string? DefaultFolder
    {
        get => _dialog.DefaultFolder;
        set => _dialog.DefaultFolder = value;
    }

    /// <summary>
    /// Selected folder.
    /// </summary>
    public string Folder
        => _dialog.Folder;

    public DialogResult ShowDialog(IWin32Window owner)
        => _dialog.ShowDialog(new WindowOwner(owner.Handle)) == DialogChoice.OK ? DialogResult.OK : DialogResult.Cancel;

    public void Dispose()
        => _dialog.Dispose();

    private sealed record WindowOwner(nint Handle) : IWindowOwner;
}
