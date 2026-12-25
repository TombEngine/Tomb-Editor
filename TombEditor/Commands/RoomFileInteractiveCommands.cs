#nullable enable

using Microsoft.Win32;
using System.Collections.Generic;
using System.Threading;
using TombEditor.LevelResources;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombEditor.Commands;

/// <summary>The bodies of the interactive commands that export rooms to a geometry file and import them from one (<see cref="RoomGeometryFiles"/>), which the Rooms group claims.</summary>
internal static class RoomFileInteractiveCommands
{
    /// <summary>Asks for a file and for the settings of its format, and exports rooms on a thread of its own.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="rooms">The rooms.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Export(Editor editor, IEnumerable<Room> rooms, IWindowOwner? owner)
    {
        if (AskForExportFile(editor, owner) is not { } fileName)
            return;

        var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryExportSettingsPresets, new() { Export = true, ExportRoom = true });

        viewModel.SelectPreset(editor.Settings.Get(UiStateSettings.GeometryExportPreset));
        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return;

        _ = editor.Settings.SetAsync(UiStateSettings.GeometryExportPreset, viewModel.SelectedPreset?.Name ?? string.Empty);

        BaseGeometryExporter exporter = BaseGeometryExporter.CreateForFile(
            fileName,
            viewModel.GetCurrentSettings(),
            texture => texture is LevelTexture levelTexture ? editor.Level.Settings.MakeAbsolute(levelTexture.Path) : string.Empty);

        // Asked for before the thread starts: the level can be closed while it writes, and its services with it.
        RoomGeometryFiles files = editor.Service<RoomGeometryFiles>();

        new Thread(() => files.Export(rooms, exporter, fileName)).Start();
    }

    /// <summary>Asks for a file and imports the rooms that it holds.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    public static void Import(Editor editor, IWindowOwner? owner)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import rooms",
            Filter = BaseGeometryImporter.FileExtensions.GetFilter(),
            FileName = editor.SelectedRoom.Name
        };

        if (dialog.ShowDialog(owner) == true)
            editor.Service<RoomGeometryFiles>().Import(dialog.FileName);
    }

    // Asks until the path has only characters that the exporters can write.
    private static string? AskForExportFile(Editor editor, IWindowOwner? owner)
    {
        while (true)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Export current room",
                Filter = BaseGeometryExporter.FileExtensions.GetFilter(true),
                AddExtension = true,
                DefaultExt = "dae",
                FileName = editor.SelectedRoom.Name
            };

            if (dialog.ShowDialog(owner) != true)
                return null;

            if (dialog.FileName.IsANSI())
                return dialog.FileName;

            UserDialogs.NonANSIFilePathError(owner);
        }
    }
}
