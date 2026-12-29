using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF.CustomControls;
using System;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Types;
using TombLib.WPF.CustomControls;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>Every change that a person makes to an animation in the window of the animation editor is one undo step.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorUndoTests
{
    [TestMethod]
    [DataRow("insert", "0")]
    [DataRow("insert", "many")]
    [DataRow("delete", "1")]
    [DataRow("resample", "1")]
    public void ANumberThatIsRejected_LeavesNoUndoStepAndNoChange(string way, string number)
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            string before = editor.Editor.Describe();

            Ask(CommandOf(editor, way), number);

            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
            Assert.IsFalse(editor.SaveCommand.CanExecute(null), "Nothing changed, so nothing is to save.");
            Assert.AreEqual(before, editor.Editor.Describe());
        });
    }

    [TestMethod]
    [DataRow("insert")]
    [DataRow("delete")]
    [DataRow("resample")]
    public void ANumberThatIsTaken_IsOneStep(string way)
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            UndoSteps.Check(editor, () => Ask(CommandOf(editor, way), "2"));
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
        });
    }

    [TestMethod]
    public void EveryFieldIsAStepOfItsOwn_AlsoWithoutTheKeyboardInIt()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Select(1);
            editor.Parameters.StateNames.AddRange(["5", "6"]);

            // The arrow buttons of a number box and the check boxes leave the keyboard where it is.
            UndoSteps.Check(editor,
                () => editor.Parameters.AnimName = "Renamed",
                () => editor.Parameters.StepState(1),
                () => editor.Parameters.FrameRate = 2,
                () => editor.Parameters.EndFrame = 7,
                () => editor.Parameters.NextAnimation = 0,
                () => editor.Parameters.NextFrame = 3,
                () => editor.Parameters.StartVertVel = 1.5,
                () => editor.Parameters.EndVertVel = 2.5,
                () => editor.Parameters.StartHorVel = 3.5,
                () => editor.Parameters.EndHorVel = 4.5,
                () => editor.Parameters.BlendFrameCount = 9,
                () => editor.KeyFrame.BBoxMinX = -500,
                () => editor.KeyFrame.BBoxMinY = -501,
                () => editor.KeyFrame.BBoxMinZ = -502,
                () => editor.KeyFrame.BBoxMaxX = 500,
                () => editor.KeyFrame.BBoxMaxY = 501,
                () => editor.KeyFrame.BBoxMaxZ = 502,
                () => editor.Parameters.RootPosY = true,
                () => editor.Parameters.RootPosZ = true,
                () => editor.Parameters.RootPosZ = false,
                () => editor.Parameters.RootRotX = true);
        });
    }

    [TestMethod]
    public void TypingInOneField_IsOneStep()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () =>
            {
                editor.Parameters.AnimName = "R";
                editor.Parameters.AnimName = "Ru";
                editor.Parameters.AnimName = "Run";
            },
            () =>
            {
                editor.KeyFrame.BBoxMinX = -300;
                editor.KeyFrame.BBoxMinX = -301;
                editor.KeyFrame.BBoxMinX = -302;
            }));
    }

    [TestMethod]
    public void AnEditAfterAnotherStep_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () => editor.Parameters.EndFrame = 2,
            () => editor.FrameTools.ResampleAnimationToFramerateCommand.Execute(null),
            () => editor.Parameters.EndFrame = 1,
            () => editor.Editor.UpdateTransform(0, Vector3.Zero, new Vector3(300.0f, 0.0f, 0.0f)),
            () => editor.Parameters.EndFrame = 3,
            () => editor.Editor.UpdateTransform(0, Vector3.Zero, new Vector3(600.0f, 0.0f, 0.0f))));
    }

    [TestMethod]
    public void AnEditAfterAnUndo_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            string before = editor.Editor.Describe();

            editor.Parameters.EndFrame = 2;
            editor.UndoCommand.Execute(null);
            editor.Parameters.EndFrame = 1;
            editor.UndoCommand.Execute(null);

            Assert.AreEqual(before, editor.Editor.Describe());
            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
        });
    }

    [TestMethod]
    public void TwoNumbersInTheSameBoxWithEnter_AreTwoSteps()
    {
        AnimationEditorInWindow.Run((editor, view, window) => UndoSteps.Check(editor,
            () => window.TypeAndEnter(view, "Parameters.EndFrame", "2"),
            () => window.TypeAndEnter(view, "Parameters.EndFrame", "3"),
            () => window.TypeAndEnter(view, "KeyFrame.BBoxMaxX", "250"),
            () => window.TypeAndEnter(view, "KeyFrame.BBoxMaxX", "260"),
            () => window.TypeAndEnter(view, "Parameters.BlendFrameCount", "5"),
            () => window.TypeAndEnter(view, "Parameters.BlendFrameCount", "6")), TRVersion.Game.TombEngine);
    }

    [TestMethod]
    public void TwoStatesThatArePickedOrTyped_AreTwoSteps()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () => editor.Parameters.StateIdText = "7",
            () => editor.Parameters.StateIdText = "8",
            () => editor.Parameters.SelectedStateName = "9",
            () => editor.Parameters.SelectedStateName = "10"));
    }

    [TestMethod]
    public void TheBoxOfAnotherFrame_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();

            UndoSteps.Check(editor,
                () => editor.KeyFrame.BBoxMinX = -300,
                () =>
                {
                    timeline.Value = 1;
                    editor.KeyFrame.BBoxMinX = -400;
                },
                () =>
                {
                    timeline.SelectionStart = 0;
                    timeline.SelectionEnd = 2;
                    editor.KeyFrame.BBoxMinX = -500;
                });
        });
    }

    [TestMethod]
    public void ATransformOfAnotherFrameOrOfMoreFrames_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();

            UndoSteps.Check(editor,
                () => editor.KeyFrame.TranslationX = 300.0,
                () =>
                {
                    timeline.Value = 1;
                    editor.KeyFrame.TranslationX = 400.0;
                },
                () =>
                {
                    timeline.SelectionStart = 0;
                    timeline.SelectionEnd = 2;
                    editor.KeyFrame.TranslationX = 500.0;
                });
        });
    }

    [TestMethod]
    public void AnUndoOfANumber_KeepsTheKeyFrames_AndDropsWhatTheCommandsWindowOnlyShows()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Select(1);
            editor.Parameters.EndFrame = 3;

            string changed = editor.Editor.Describe();
            Animation keyFrames = editor.Editor.CurrentAnim.DirectXAnimation;

            editor.Dialogs.EditAnimCommands(null);
            InputWindow.Flush();
            AnimCommandsEditorWindowViewModel commands = EditorToolWindows.Of(editor.Editor.Session).Find<AnimCommandsEditorWindowViewModel>()!;
            commands.AddRowCommand.Execute(null);
            Assert.AreNotEqual(changed, editor.Editor.Describe());

            editor.UndoCommand.Execute(null);
            Assert.AreSame(keyFrames, editor.Editor.CurrentAnim.DirectXAnimation);

            editor.RedoCommand.Execute(null);
            Assert.AreEqual(changed, editor.Editor.Describe());
            Assert.AreEqual(editor.Editor.CurrentAnim.WadAnimation.AnimCommands.Count, commands.Rows.Count);
        });
    }

    [TestMethod]
    public void TypingOnInAFieldAfterASave_IsAChangeAndAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Parameters.AnimName = "A";
            editor.KeyFrame.BBoxMinX = -300;
            editor.SaveCommand.Execute(null);

            editor.KeyFrame.BBoxMinX = -301;
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
            editor.SaveCommand.Execute(null);
            string saved = editor.Editor.Describe();

            editor.Parameters.AnimName = "AB";
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));

            editor.UndoCommand.Execute(null);
            Assert.AreEqual(saved, editor.Editor.Describe());
        });
    }

    [TestMethod]
    public void AnUndoAndARedoAfterASave_AreChangesToSave()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Parameters.EndFrame = 2;
            editor.SaveCommand.Execute(null);
            Assert.IsFalse(editor.SaveCommand.CanExecute(null));

            editor.UndoCommand.Execute(null);
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));

            editor.SaveCommand.Execute(null);
            editor.RedoCommand.Execute(null);
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
            Assert.AreEqual(2.0, editor.Parameters.EndFrame);
        });
    }

    [TestMethod]
    public void EveryDragAndDoubleClickAndPresetOfTheBlendCurve_IsOneStep()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            editor.Select(1);
            InputWindow.Flush();
            BezierCurveEditor curve = InputWindow.Find<BezierCurveEditor>(view).First();

            UndoSteps.Check(editor,
                () => Drag(curve, 1),
                () => Drag(curve, 2),
                () => editor.Parameters.BlendPresetIndex = 1,
                () => editor.Parameters.BlendPresetIndex = 2,
                () => curve.RaiseEvent(DoubleClick()));

            Assert.AreEqual(BezierCurve2.Linear, editor.Editor.CurrentAnim.WadAnimation.BlendCurve);
            Assert.AreEqual(BezierCurve2.Linear, curve.Value);
        }, TRVersion.Game.TombEngine);
    }

    [TestMethod]
    public void AClickOnTheBlendCurveThatMovesNothing_IsNoStep()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            BezierCurveEditor curve = InputWindow.Find<BezierCurveEditor>(view).First();

            Assert.IsTrue(curve.BeginDrag(curve.GetScreenPoints()[1]));
            curve.EndDrag();
            curve.RaiseEvent(DoubleClick());
            editor.Parameters.BlendPresetIndex = 0;

            Assert.IsFalse(editor.UndoCommand.CanExecute(null), "The curve is linear already.");
            Assert.IsFalse(editor.SaveCommand.CanExecute(null));
        }, TRVersion.Game.TombEngine);
    }

    [TestMethod]
    public void APresetOfTheBlendCurve_IsAChangeToSave()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Parameters.BlendPresetIndex = 1;

            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
        });
    }

    [TestMethod]
    public void AnUndoWhileAHandleIsDragged_LeavesTheRestOfTheDragAStep()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            BezierCurveEditor curve = InputWindow.Find<BezierCurveEditor>(view).First();
            string before = editor.Editor.Describe();

            Assert.IsTrue(curve.BeginDrag(curve.GetScreenPoints()[1]));
            curve.DragTo(new Point(40.0, 40.0));
            editor.UndoCommand.Execute(null);
            Assert.AreEqual(before, editor.Editor.Describe());

            curve.DragTo(new Point(50.0, 50.0));
            curve.EndDrag();
            Assert.AreNotEqual(before, editor.Editor.Describe());

            editor.UndoCommand.Execute(null);
            Assert.AreEqual(before, editor.Editor.Describe());
        }, TRVersion.Game.TombEngine);
    }

    private static IRelayCommand CommandOf(AnimationEditorWindowViewModel editor, string way) => way switch
    {
        "insert" => editor.FrameTools.InsertFramesAfterCurrentCommand,
        "delete" => editor.FrameTools.DeleteEveryNthFrameCommand,
        _ => editor.FrameTools.ResampleAnimationCommand
    };

    private static void Ask(IRelayCommand command, string number)
    {
        using var answer = new InputBoxAnswer(number);

        command.Execute(null);

        Assert.IsTrue(answer.WasAsked);
    }

    private static void Drag(BezierCurveEditor curve, int handle)
    {
        Point start = curve.GetScreenPoints()[handle];

        Assert.IsTrue(curve.BeginDrag(start));
        curve.DragTo(new Point(start.X + (handle == 1 ? 10.0 : -10.0), 40.0));
        curve.DragTo(new Point(start.X + (handle == 1 ? 20.0 : -20.0), 50.0));
        curve.EndDrag();
    }

    private static MouseButtonEventArgs DoubleClick()
    {
        var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent };

        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.GetSetMethod(true)!.Invoke(click, [2]);

        return click;
    }
}
