#nullable enable

using Microsoft.Win32;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.LevelResources;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombEditor.Commands;

/// <summary>The bodies of the interactive commands that export rooms to a geometry file and import them from one (<see cref="RoomGeometryFiles"/>), which the Rooms group claims.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="files">Reads and writes the geometry files.</param>
internal sealed class RoomFileInteractiveCommands(LevelSession session, ISelectionService selection, ISettings settings, RoomGeometryFiles files)
{
    /// <summary>Asks for a file and for the settings of its format, and exports the selected rooms on a thread of its own.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <returns>How it ended; the file is written after that (<see cref="CommandEnd.InBackground"/>).</returns>
    public CommandEnd ExportSelected(IWindowOwner? owner)
        => Export(selection.Rooms, owner);

    private CommandEnd Export(IEnumerable<Room> rooms, IWindowOwner? owner)
    {
        if (AskForExportFile(owner) is not { } fileName)
            return CommandEnd.Cancelled;

        var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryExportSettingsPresets, new() { Export = true, ExportRoom = true });

        viewModel.SelectPreset(settings.Get(UiStateSettings.GeometryExportPreset));
        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return CommandEnd.Cancelled;

        _ = settings.SetAsync(UiStateSettings.GeometryExportPreset, viewModel.SelectedPreset?.Name ?? string.Empty);

        BaseGeometryExporter exporter = BaseGeometryExporter.CreateForFile(
            fileName,
            viewModel.GetCurrentSettings(),
            texture => texture is LevelTexture levelTexture ? session.Level.Settings.MakeAbsolute(levelTexture.Path) : string.Empty);

        // The level can be closed while the thread writes, so the thread works with what this class has already and asks the session for nothing.
        return WriteInBackground(rooms, exporter, fileName);
    }

    /// <summary>Writes rooms to a file on a thread of its own, which tells the user how it went.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <param name="exporter">The exporter of the format of the file.</param>
    /// <param name="fileName">The full path of the file.</param>
    /// <returns>The end of the command that asked for the file.</returns>
    internal CommandEnd WriteInBackground(IEnumerable<Room> rooms, BaseGeometryExporter exporter, string fileName)
    {
        // A thread of the pool would end with the editor, in the middle of the file.
        var written = new TaskCompletionSource<CommandEnd>(TaskCreationOptions.RunContinuationsAsynchronously);
        new Thread(() => written.SetResult(files.Export(rooms, exporter, fileName))).Start();

        return CommandEnd.InBackground(written.Task);
    }

    /// <summary>Asks for a file and imports the rooms that it holds.</summary>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Import(IWindowOwner? owner)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import rooms",
            Filter = BaseGeometryImporter.FileExtensions.GetFilter(),
            FileName = selection.Room?.Name ?? string.Empty
        };

        return dialog.ShowDialog(owner) == true ? files.Import(dialog.FileName) : CommandEnd.Cancelled;
    }

    // Asks until the path has only characters that the exporters can write.
    private string? AskForExportFile(IWindowOwner? owner)
    {
        while (true)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export current room",
                Filter = BaseGeometryExporter.FileExtensions.GetFilter(true),
                AddExtension = true,
                DefaultExt = "dae",
                FileName = selection.Room?.Name ?? string.Empty
            };

            if (dialog.ShowDialog(owner) != true)
                return null;

            if (dialog.FileName.IsANSI())
                return dialog.FileName;

            UserDialogs.NonANSIFilePathError(owner);
        }
    }
}
