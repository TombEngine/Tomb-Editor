using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombEditor.Tests.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.FlybyCamera;

/// <summary>
/// Previous and Next of the flyby camera window step through the cameras of the sequence. OK keeps the edits of all of them as one undo step, and Cancel takes all of them back.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FlybyCameraWindowViewModelTests
{
    [TestMethod]
    public void SteppingShowsTheValuesOfTheOtherCamera_AndSelectsIt()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance[] cameras = AddSequence(editor);
        var viewModel = new FlybyCameraWindowViewModel(cameras[0], editor);

        Assert.IsFalse(viewModel.PreviousCommand.CanExecute(null));
        Assert.IsTrue(viewModel.NextCommand.CanExecute(null));

        viewModel.NextCommand.Execute(null);

        Assert.AreEqual(1m, viewModel.Number);
        Assert.AreEqual(2m, viewModel.Speed);
        Assert.IsTrue(viewModel.Flags[1].IsChecked);
        Assert.IsFalse(viewModel.Flags[0].IsChecked);
        Assert.AreSame(cameras[1], editor.SelectedObject);
        Assert.IsTrue(viewModel.PreviousCommand.CanExecute(null));

        viewModel.NextCommand.Execute(null);

        Assert.IsFalse(viewModel.NextCommand.CanExecute(null));
    }

    [TestMethod]
    public void OkIsOneStepForAllChangedCameras()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance[] cameras = AddSequence(editor);
        var viewModel = new FlybyCameraWindowViewModel(cameras[0], editor);
        List<ObjectInstance> announced = [];
        editor.EditorEventRaised += obj => announced.AddRange(obj is Editor.ObjectChangedEvent change ? [change.Object] : []);

        FlybyCameraEditing.Edit(editor, viewModel, () =>
        {
            EditTheFirstAndTheLastCamera(viewModel);
            viewModel.ConfirmCommand.Execute(null);
            viewModel.EndPreview();
        });

        AssertSpeeds(cameras, 11.0f, 2.0f, 13.0f);
        CollectionAssert.AreEquivalent(new[] { cameras[0], cameras[2] }, announced);

        editor.UndoManager.Undo();

        AssertSpeeds(cameras, 1.0f, 2.0f, 3.0f);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The window made one step.");

        editor.UndoManager.Redo();

        AssertSpeeds(cameras, 11.0f, 2.0f, 13.0f);
    }

    [TestMethod]
    public void CancelTakesTheEditsOfAllCamerasBack_AndMakesNoStep()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance[] cameras = AddSequence(editor);
        var viewModel = new FlybyCameraWindowViewModel(cameras[0], editor);

        FlybyCameraEditing.Edit(editor, viewModel, () =>
        {
            EditTheFirstAndTheLastCamera(viewModel);
            viewModel.CancelCommand.Execute(null);
            viewModel.EndPreview();
        });

        AssertSpeeds(cameras, 1.0f, 2.0f, 3.0f);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void OkAfterOnlySteppingMakesNoStep()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance[] cameras = AddSequence(editor);
        var viewModel = new FlybyCameraWindowViewModel(cameras[0], editor);

        FlybyCameraEditing.Edit(editor, viewModel, () =>
        {
            viewModel.NextCommand.Execute(null);
            viewModel.NextCommand.Execute(null);
            viewModel.ConfirmCommand.Execute(null);
        });

        Assert.AreEqual(0, viewModel.ChangedCameras.Count);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    private static void EditTheFirstAndTheLastCamera(FlybyCameraWindowViewModel viewModel)
    {
        viewModel.Speed = 11m;
        viewModel.NextCommand.Execute(null);
        viewModel.NextCommand.Execute(null);
        viewModel.Speed = 13m;
    }

    private static void AssertSpeeds(FlybyCameraInstance[] cameras, params float[] expected)
        => CollectionAssert.AreEqual(expected, cameras.Select(camera => camera.Speed).ToArray());

    // Three cameras of one sequence, with the speeds 1 to 3 and the flag of their number.
    private static FlybyCameraInstance[] AddSequence(Editor editor)
    {
        FlybyCameraInstance[] cameras = [.. Enumerable.Range(0, 3).Select(number => new FlybyCameraInstance
        {
            Number = (ushort)number,
            Speed = 1.0f + number,
            Flags = (ushort)(1 << number)
        })];

        foreach (FlybyCameraInstance camera in cameras)
            editor.SelectedRoom.AddObject(editor.Level, camera);

        return cameras;
    }
}
