using System.Windows.Threading;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.FlybyCamera;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Tests.Infrastructure;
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
        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(cameras[0]);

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
        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(cameras[0]);
        List<ObjectInstance> announced = [];
        editor.EditorEventRaised += obj => announced.AddRange(obj is Editor.ObjectChangedEvent change ? [change.Object] : []);

        editor.Service<FlybyCameraEditing>().Edit(viewModel, () =>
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
        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(cameras[0]);

        editor.Service<FlybyCameraEditing>().Edit(viewModel, () =>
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
        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(cameras[0]);

        editor.Service<FlybyCameraEditing>().Edit(viewModel, () =>
        {
            viewModel.NextCommand.Execute(null);
            viewModel.NextCommand.Execute(null);
            viewModel.ConfirmCommand.Execute(null);
        });

        Assert.AreEqual(0, viewModel.ChangedCameras.Count);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void TheFlybyTimelineKeepsItsCamerasOnCancel_AndFollowsOk()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        FlybyCameraInstance[] cameras = AddSequence(editor);
        editor.SelectedRoom.AddObject(editor.Level, new FlybyCameraInstance { Sequence = 1 });
        var timeline = new FlybyTimelineViewModel(editor, Dispatcher.CurrentDispatcher);

        try
        {
            editor.SelectedObject = cameras[0];
            editor.HasUnsavedChanges = false;

            MoveTheFirstCameraToTheOtherSequence(editor, cameras[0], viewModel => viewModel.CancelCommand.Execute(null));

            Assert.AreEqual((ushort)0, timeline.SelectedSequence);
            CollectionAssert.AreEqual(cameras, timeline.CameraList.Select(item => item.Camera).ToArray());
            Assert.AreEqual(cameras[0].Fov, timeline.CameraFov);
            Assert.IsFalse(editor.HasUnsavedChanges, "A cancelled edit leaves nothing to save.");

            MoveTheFirstCameraToTheOtherSequence(editor, cameras[0], viewModel => viewModel.ConfirmCommand.Execute(null));

            timeline.SelectedSequence = 0;
            CollectionAssert.AreEqual(new[] { cameras[1], cameras[2] }, timeline.CameraList.Select(item => item.Camera).ToArray());
        }
        finally
        {
            timeline.Cleanup();
        }
    }

    // Steps away from the camera and back, so that the timeline reads the level again while the edits are pending.
    private static void MoveTheFirstCameraToTheOtherSequence(Editor editor, FlybyCameraInstance camera, Action<FlybyCameraWindowViewModel> close)
    {
        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(camera);

        editor.Service<FlybyCameraEditing>().Edit(viewModel, () =>
        {
            viewModel.Sequence = 1m;
            viewModel.Fov = 40m;
            viewModel.NextCommand.Execute(null);
            viewModel.PreviousCommand.Execute(null);

            Assert.AreEqual(1m, viewModel.Sequence);
            Assert.AreEqual(40m, viewModel.Fov);

            close(viewModel);
            viewModel.EndPreview();
        });
    }

    private static void EditTheFirstAndTheLastCamera(FlybyCameraWindowViewModel viewModel)
    {
        viewModel.Speed = 11m;
        viewModel.NextCommand.Execute(null);
        viewModel.NextCommand.Execute(null);
        viewModel.Speed = 13m;
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, (ushort)3, 7)]
    [DataRow(TRVersion.Game.TR4, (ushort)12, 12)]
    [DataRow(TRVersion.Game.TR5, (ushort)3, 15)]
    [DataRow(TRVersion.Game.TRNG, (ushort)3, 255)]
    public void TheWindowOffersTheSequencesOfTheEngine_AndTheOneThatTheCameraHas(TRVersion.Game version, ushort sequence, int highest)
    {
        using var services = new DialogServiceScope();
        using Editor editor = UndoTestSupport.CreateEditor();
        editor.Level.Settings.GameVersion = version;

        var camera = new FlybyCameraInstance { Sequence = sequence };
        editor.SelectedRoom.AddObject(editor.Level, camera);

        var viewModel = editor.MakeWindow<FlybyCameraWindowViewModel>(camera);

        Assert.AreEqual(highest, viewModel.MaxSequence);
        Assert.AreEqual(sequence, viewModel.Sequence);
    }

    [TestMethod]
    public void TheTimelineAddsNoSequenceThatTheEngineHasNoRoomFor()
    {
        using var services = new DialogServiceScope();
        using Editor editor = UndoTestSupport.CreateEditor();
        editor.Level.Settings.GameVersion = TRVersion.Game.TR4;

        var timeline = new FlybyTimelineViewModel(editor, Dispatcher.CurrentDispatcher);

        for (int i = 0; i < 10; i++)
            timeline.AddSequenceCommand.Execute(null);

        CollectionAssert.AreEqual(Enumerable.Range(0, 8).Select(static sequence => (ushort)sequence).ToArray(), timeline.AvailableSequences.ToArray());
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
