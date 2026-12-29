#nullable enable

using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// <param name="values">The file and the settings when it has a path, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended; the file is written after that (<see cref="CommandEnd.InBackground"/>).</returns>
    public CommandEnd ExportSelected(IWindowOwner? owner, InteractiveCommandValues? values = null)
    {
        if (values?.Path is { Length: > 0 } path)
            return Export(owner, Path.GetFullPath(path), values.Replace, values.Preset);

        if (AskForExportFile(owner) is not { } fileName)
            return CommandEnd.Cancelled;

        var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryExportSettingsPresets, new() { Export = true, ExportRoom = true });

        viewModel.SelectPreset(settings.Get(UiStateSettings.GeometryExportPreset));
        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return CommandEnd.Cancelled;

        _ = settings.SetAsync(UiStateSettings.GeometryExportPreset, viewModel.SelectedPreset?.Name ?? string.Empty);

        return Export(fileName, viewModel.GetCurrentSettings());
    }

    private CommandEnd Export(IWindowOwner? owner, string fileName, bool? replaces, string? presetName)
    {
        string[] formats = [.. BaseGeometryExporter.FileExtensions.SelectMany(static format => format.Extensions)];

        if (!formats.Contains(Path.GetExtension(fileName).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
            return CommandEnd.NotPossible($"The editor does not write the format of \"{fileName}\", but {string.Join(", ", formats)}.");

        if (!fileName.IsANSI())
            return CommandEnd.NotPossible($"The path \"{fileName}\" has characters that the libraries for 3D files cannot handle.");

        List<IOGeometrySettingsPreset> presets = IOSettingsPresets.GeometryExportSettingsPresets;
        IOGeometrySettingsPreset preset = presets.Find(known => known.Name == presetName) ?? presets[0];

        return FileReplacement.Ask(owner, fileName, replaces, "Export rooms") ?? Export(fileName, preset.Settings with { Export = true, ExportRoom = true });
    }

    private CommandEnd Export(string fileName, IOGeometrySettings exportSettings)
    {
        BaseGeometryExporter exporter = BaseGeometryExporter.CreateForFile(
            fileName,
            exportSettings,
            texture => texture is LevelTexture levelTexture ? session.Level.Settings.MakeAbsolute(levelTexture.Path) : string.Empty);

        // The level can be closed while the thread writes, so the thread works with what this class has already and asks the session for nothing.
        return WriteInBackground(selection.Rooms, exporter, fileName);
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
    /// <param name="path">The full path of the file, or <see langword="null"/> to ask the user.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Import(IWindowOwner? owner, string? path = null)
    {
        if (!string.IsNullOrEmpty(path))
            return File.Exists(path) ? files.Import(path) : CommandEnd.NotPossible($"There is no file \"{path}\".");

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
