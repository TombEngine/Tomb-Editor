#nullable enable

using System;
using System.Linq;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Edits a flyby camera, and the other cameras of its sequence, in the flyby camera dialog.
/// </summary>
internal static class FlybyCameraEditing
{
    /// <summary>Shows the dialog. What it changed is one undo step, however many cameras it was.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="camera">The camera that the dialog shows first.</param>
    /// <param name="owner">The owner of the dialog.</param>
    public static void Edit(Editor editor, FlybyCameraInstance camera, IWindowOwner? owner)
    {
        var viewModel = new FlybyCameraWindowViewModel(camera, editor);

        Edit(editor, viewModel, () => DialogHost.Show(viewModel, owner));
    }

    /// <summary>Edits the cameras of a view model.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="viewModel">The view model.</param>
    /// <param name="show">Shows the dialog and returns when it is closed.</param>
    internal static void Edit(Editor editor, FlybyCameraWindowViewModel viewModel, Action show)
    {
        // An undo instance takes the values of its camera when it is made, and the dialog changes the cameras while it is open.
        var undoInstances = viewModel.Cameras.ToDictionary(camera => camera, camera => new ChangeObjectPropertyUndoInstance(editor.UndoManager, camera));

        show();

        if (viewModel.DialogResult != true || viewModel.ChangedCameras.Count == 0)
            return;

        editor.UndoManager.Push(viewModel.ChangedCameras.Select(UndoRedoInstance (camera) => undoInstances[camera]).ToList());

        foreach (FlybyCameraInstance camera in viewModel.ChangedCameras)
            editor.ObjectChange(camera, ObjectChangeType.Change);
    }
}
