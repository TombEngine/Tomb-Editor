#nullable enable

using System;
using System.Linq;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Edits a flyby camera, and the other cameras of its sequence, in the flyby camera dialog.
/// </summary>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="windows">Makes and shows the dialog.</param>
internal sealed class FlybyCameraEditing(ILevelDocument document, EditorUndoManager history, LevelWindows windows)
{
    /// <summary>Shows the dialog. What it changed is one undo step, however many cameras it was.</summary>
    /// <param name="camera">The camera that the dialog shows first.</param>
    /// <param name="owner">The owner of the dialog.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit(FlybyCameraInstance camera, IWindowOwner? owner)
    {
        FlybyCameraWindowViewModel viewModel = windows.Create<FlybyCameraWindowViewModel>(camera);

        return Edit(viewModel, () => windows.Show(viewModel, owner));
    }

    /// <summary>Edits the cameras of a view model.</summary>
    /// <param name="viewModel">The view model.</param>
    /// <param name="show">Shows the dialog and returns when it is closed.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit(FlybyCameraWindowViewModel viewModel, Action show)
    {
        // An undo instance takes the values of its camera when it is made, and the dialog changes the cameras while it is open.
        var undoInstances = viewModel.Cameras.ToDictionary(camera => camera, camera => new ChangeObjectPropertyUndoInstance(history, camera));

        show();

        if (viewModel.DialogResult != true)
            return false;

        if (viewModel.ChangedCameras.Count == 0)
            return true;

        history.Push(viewModel.ChangedCameras.Select(UndoRedoInstance (camera) => undoInstances[camera]).ToList());

        foreach (FlybyCameraInstance camera in viewModel.ChangedCameras)
            document.AnnounceObjectChange(camera, ObjectChangeType.Change);

        return true;
    }
}
