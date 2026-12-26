#nullable enable

using Nickelony.Toolkit.Dialogs;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.LevelResources;
using TombEditor.Settings;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.ViewModels;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Features.Dialogs.LevelSettings;

/// <summary>Adds and removes imported geometries of a settings clone while keeping the grid rows in sync with it.</summary>
public sealed class ImportedGeometryListEditor(
    LevelSettingsData settings,
    ObservableCollection<ImportedGeometryRow> rows,
    ISettings appSettings,
    ResourceReplacement resources,
    IDialogService dialogService,
    IMessageService messageService)
{
    private static string GetText(string key) => AppLocalization.Instance["TombEditor.ImportedGeometry." + key];

    /// <summary>Asks for 3D files and presets, then adds the chosen files as new imported geometries.</summary>
    /// <returns>The last new row, or <see langword="null"/> when nothing was added.</returns>
    public async Task<ImportedGeometryRow?> AddAsync(INotifyPropertyChanged ownerViewModel)
    {
        var owner = WPFUtils.GetWindowOwner();
        string initialDirectory = PathC.GetDirectoryNameTry(settings.LevelFilePath);
        var paths = LevelFileDialog.BrowseFiles(owner, null, initialDirectory, GetText("BrowseFilesTitle"), BaseGeometryImporter.FileExtensions);

        var importInfos = new List<KeyValuePair<ImportedGeometry, ImportedGeometryInfo>>();

        foreach (string path in paths)
        {
            if (!path.IsANSI())
            {
                UserDialogs.NonANSIFilePathError(owner);
                continue;
            }

            var ioViewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryImportSettingsPresets);
            ioViewModel.SelectPreset(appSettings.Get(UiStateSettings.GeometryImportPreset));

            if (!await dialogService.ShowDialogAsync(ownerViewModel, ioViewModel))
                continue;

            _ = appSettings.SetAsync(UiStateSettings.GeometryImportPreset, ioViewModel.SelectedPreset?.Name ?? string.Empty);

            var info = new ImportedGeometryInfo(settings.MakeRelative(path, VariableType.LevelDirectory), ioViewModel.GetCurrentSettings());
            importInfos.Add(new KeyValuePair<ImportedGeometry, ImportedGeometryInfo>(new ImportedGeometry(), info));
        }

        if (importInfos.Count == 0)
            return null;

        settings.ImportedGeometryUpdate(importInfos);
        settings.ImportedGeometries.AddRange(importInfos.Select(entry => entry.Key));

        foreach (var entry in importInfos)
            rows.Add(new ImportedGeometryRow(settings, entry.Key, resources));

        return rows[^1];
    }

    /// <summary>Removes the selected rows after the user confirms; the settings list is kept in sync.</summary>
    public void Delete(IList? selection)
    {
        var selectedRows = selection?.OfType<ImportedGeometryRow>().ToList() ?? [];

        if (selectedRows.Count == 0)
            return;

        string message = string.Format(GetText("DeleteConfirmation"), selectedRows.Count);

        if (!messageService.ShowConfirmation(message, GetText("DeleteConfirmationTitle"), defaultValue: false, isRisky: true))
            return;

        var removedGeometries = selectedRows.Select(row => row.Object).ToHashSet();
        settings.ImportedGeometries.RemoveAll(removedGeometries.Contains);

        foreach (var row in selectedRows)
            rows.Remove(row);
    }
}
