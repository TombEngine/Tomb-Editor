#nullable enable

using System;
using System.IO;
using TombEditor.Documents;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.ViewModels;

namespace TombEditor.LevelResources;

/// <summary>The models that a level takes in from their files, alone or with their first instance; each is one undo step.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="selection">The selection of the user, in whose room a model is placed.</param>
/// <param name="programSettings">The settings of the program, which keep the import preset that was used last.</param>
/// <param name="placing">Puts an instance of a model into a room.</param>
public sealed class ImportedGeometryFiles(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ISelectionService selection,
    ISettings programSettings,
    ObjectPlacing placing)
{
    private LevelSettings Settings
        => session.Level.Settings;

    /// <summary>Loads a model with the import settings that the user gives and adds it to the level. A model that cannot be read is added too, with its load error.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="chosenPath">The file, or <see langword="null"/> to ask the user for it.</param>
    /// <returns>The model, or <see langword="null"/> when the user canceled.</returns>
    public ImportedGeometry? Add(IWindowOwner owner, string? chosenPath = null)
    {
        if (!history.EnsureNoResourceChangePending() || Load(owner, chosenPath) is not { } geometry)
            return null;

        AddLoaded(geometry).Dispose();
        return geometry;
    }

    /// <summary>
    /// Adds a loaded model to the level. Dispose the returned scope to push the undo step, after adding what belongs to the same user action, for example the first instance of the model.
    /// </summary>
    /// <param name="geometry">The model.</param>
    /// <returns>The scope of the undo step.</returns>
    public ResourceChangeScope AddLoaded(ImportedGeometry geometry)
    {
        ResourceChangeScope undo = history.BeginResourceChange(settings => settings.ImportedGeometries.Add(geometry));

        try
        {
            Settings.ImportedGeometries.Add(geometry);
            document.AnnounceLoadedImportedGeometriesChange();
        }
        catch
        {
            undo.Fail();
            throw;
        }

        return undo;
    }

    /// <summary>Places a model in the selected room, and loads it first when the level does not have it.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The sector.</param>
    /// <param name="file">The full path of the file.</param>
    /// <returns><see langword="false"/> when the file does not exist or the user canceled.</returns>
    public bool Place(IWindowOwner owner, VectorInt2 position, string file)
    {
        if (!File.Exists(file) || selection.Room is not { } room || !history.EnsureNoResourceChangePending())
            return false;

        string path = Settings.MakeRelative(file, VariableType.LevelDirectory);

        ImportedGeometry? loaded = Settings.ImportedGeometries.Find(
            item => Settings.MakeRelative(item.Info.Path, VariableType.LevelDirectory).Equals(path, StringComparison.InvariantCultureIgnoreCase));

        if (loaded is not null)
        {
            var instance = new ImportedGeometryInstance { Model = loaded };

            placing.Place(room, position, instance);
            history.PushObjectCreated(instance);
        }
        else if (Load(owner, path) is { } geometry)
        {
            PlaceLoaded(geometry, position);
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>Adds a loaded model to the level and places its first instance in the selected room.</summary>
    /// <param name="geometry">The model.</param>
    /// <param name="position">The sector.</param>
    public void PlaceLoaded(ImportedGeometry geometry, VectorInt2 position)
    {
        if (selection.Room is not { } room)
            return;

        using ResourceChangeScope undo = AddLoaded(geometry);
        var instance = new ImportedGeometryInstance { Model = geometry };

        placing.Place(room, position, instance);
        undo.AddCompanion(new AddRemoveObjectUndoInstance(history, instance, true));
    }

    // The level does not change.
    private ImportedGeometry? Load(IWindowOwner owner, string? chosenPath)
    {
        string? path = chosenPath ?? LevelFileDialog.BrowseFile(owner, Settings, PathC.GetDirectoryNameTry(Settings.LevelFilePath),
            "Load imported geometry", BaseGeometryImporter.FileExtensions, VariableType.LevelDirectory, false);

        if (string.IsNullOrEmpty(path))
            return null;

        var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryImportSettingsPresets);

        viewModel.SelectPreset(programSettings.Get(UiStateSettings.GeometryImportPreset));
        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return null;

        _ = programSettings.SetAsync(UiStateSettings.GeometryImportPreset, viewModel.SelectedPreset?.Name ?? string.Empty);

        var geometry = new ImportedGeometry();

        Settings.ImportedGeometryUpdate(geometry, new ImportedGeometryInfo(path, viewModel.GetCurrentSettings()));
        return geometry;
    }
}
