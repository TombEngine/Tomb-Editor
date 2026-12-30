using System.Numerics;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.Camera;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.Dialogs.Memo;
using TombEditor.Features.Dialogs.Moveable;
using TombEditor.Features.Dialogs.Sink;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Features.Dialogs.Static;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>An accepted window of an object is one undo step with everything that it changed; a canceled one, and one that was accepted without a change, leave no step.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectWindowEditingTests
{
    [TestMethod]
    public void TheWindowOfACamera_IsOneStep()
    {
        AssertIsOneStep(
            new CameraInstance { MoveTimer = 3 },
            static (camera, workspace) => workspace.MakeWindow<CameraWindowViewModel>(camera),
            static viewModel => (viewModel.MoveTimer, viewModel.GlideOut) = (9, true),
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static camera => (camera.CameraMode, camera.MoveTimer, camera.GlideOut));
    }

    [TestMethod]
    public void TheWindowOfASink_IsOneStep()
    {
        AssertIsOneStep(
            new SinkInstance { Strength = 4 },
            static (sink, _) => new SinkWindowViewModel(sink),
            static viewModel => viewModel.Strength = 20,
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static sink => sink.Strength);
    }

    [TestMethod]
    public void TheWindowOfASoundSource_IsOneStep()
    {
        AssertIsOneStep(
            new SoundSourceInstance { SoundId = 12 },
            static (soundSource, workspace) => workspace.MakeWindow<SoundSourceWindowViewModel>(soundSource, new Action(static () => { })),
            static viewModel => viewModel.SelectedPlayMode = viewModel.PlayModes.First(mode => mode != viewModel.SelectedPlayMode),
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static soundSource => (soundSource.SoundId, soundSource.PlayMode));
    }

    [TestMethod]
    public void TheWindowOfAMemo_IsOneStep()
    {
        AssertIsOneStep(
            new MemoInstance { Text = "before" },
            static (memo, _) => new MemoWindowViewModel(memo),
            static viewModel => (viewModel.Text, viewModel.AlwaysDisplay) = ("after", !viewModel.AlwaysDisplay),
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static memo => (memo.Text, memo.AlwaysDisplay));
    }

    [TestMethod]
    public void TheWindowOfATrigger_IsOneStep()
    {
        AssertIsOneStep(
            new TriggerInstance(new RectangleInt2(2, 2, 3, 3)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0), CodeBits = 31 },
            static (trigger, workspace) =>
            {
                var viewModel = workspace.MakeWindow<TriggerWindowViewModel>(trigger, workspace.Level);

                // The view gives the parameters of the trigger to the view model when it opens.
                viewModel.LoadTrigger(trigger);
                viewModel.SetCurrentParameters(trigger.TriggerType, trigger.TargetType, trigger.Plugin, trigger.Target, trigger.Timer, trigger.Extra);

                return viewModel;
            },
            static viewModel => (viewModel.OneShot, viewModel.Bit1) = (true, false),
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static trigger => (trigger.TriggerType, trigger.TargetType, trigger.Target, trigger.OneShot, trigger.CodeBits));
    }

    [TestMethod]
    public void TheWindowOfAMoveable_IsOneStep_AlsoWithAColorThatWasPickedInIt()
    {
        AssertIsOneStep(
            new MoveableInstance { Ocb = 1, Color = new Vector3(0.5f, 1.0f, 1.5f) },
            static (moveable, workspace) => workspace.MakeWindow<MoveableWindowViewModel>(moveable),
            static viewModel =>
            {
                viewModel.OcbText = "7";
                viewModel.PickColorCommand.Execute(null);
            },
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static moveable => (moveable.Ocb, moveable.CodeBits, moveable.Invisible, moveable.ClearBody, moveable.Color));
    }

    [TestMethod]
    public void TheWindowOfAStaticMesh_IsOneStep_AlsoWithAColorThatWasPickedInIt()
    {
        AssertIsOneStep(
            new StaticInstance { Ocb = 1, Color = new Vector3(0.5f, 1.0f, 1.5f) },
            static (staticMesh, workspace) => workspace.MakeWindow<StaticWindowViewModel>(staticMesh),
            static viewModel =>
            {
                viewModel.OcbText = "7";
                viewModel.PickColorCommand.Execute(null);
            },
            static viewModel => viewModel.ConfirmCommand.Execute(null),
            static staticMesh => (staticMesh.Ocb, staticMesh.Color));
    }

    [TestMethod]
    public void TheWindowOfAnImportedGeometry_IsOneStep_AlsoWithAColorThatWasPickedInIt()
    {
        AssertIsOneStep(
            new ImportedGeometryInstance { Color = new Vector3(0.3f, 1.0f, 1.5f) },
            static (geometry, workspace) => workspace.MakeWindow<ImportedGeometryWindowViewModel>(geometry, workspace.Level.Settings),
            static viewModel =>
            {
                viewModel.Hidden = true;
                viewModel.PickColorCommand.Execute(null);
            },
            static viewModel => viewModel.OkCommand.Execute(null),
            static geometry => (geometry.Color, geometry.Hidden),
            static viewModel => viewModel.NewLevelSettings);
    }

    // Edits the object in its window and cancels, accepts without an edit, and accepts the edit, and looks at the object and the history after each.
    private static void AssertIsOneStep<TInstance, TViewModel, TValues>(
        TInstance instance,
        Func<TInstance, Workspace, TViewModel> open,
        Action<TViewModel> edit,
        Action<TViewModel> confirm,
        Func<TInstance, TValues> read,
        Func<TViewModel, LevelSettings>? newSettings = null)
        where TInstance : ObjectInstance
        where TViewModel : DialogViewModel
    {
        using var services = new DialogServiceScope { PickedColor = new Vector3(1.0f, 0.0f, 0.0f) };
        using var workspace = Workspace.Create();

        _ = workspace.Room.AddObject(workspace.Level, instance);

        TValues before = read(instance);

        Show(edit);

        Assert.AreEqual(before, read(instance), "Cancel keeps the object.");
        Assert.IsFalse(workspace.Undo.UndoPossible, "Cancel leaves no step.");

        workspace.Document.MarkSaved();

        Show(confirm);

        Assert.AreEqual(before, read(instance), "OK without an edit keeps the object.");
        Assert.IsFalse(workspace.Undo.UndoPossible, "OK without an edit leaves no step.");

        if (newSettings is null)
            Assert.IsFalse(workspace.Document.HasUnsavedChanges, "OK without an edit does not change the level.");

        Show(viewModel =>
        {
            edit(viewModel);
            confirm(viewModel);
        });

        TValues after = read(instance);

        Assert.AreNotEqual(before, after);
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);

        for (int round = 0; round < 2; round++)
        {
            workspace.Undo.Undo();

            Assert.AreEqual(before, read(instance));
            Assert.IsFalse(workspace.Undo.UndoPossible, "The window made one step.");

            workspace.Undo.Redo();

            Assert.AreEqual(after, read(instance));
        }

        void Show(Action<TViewModel> use)
        {
            TViewModel viewModel = open(instance, workspace);

            workspace.Get<ObjectWindowEditing>().Edit(
                instance,
                viewModel,
                () =>
                {
                    use(viewModel);
                    viewModel.OnClosed();
                },
                newSettings is null ? null : () => newSettings(viewModel));
        }
    }
}
