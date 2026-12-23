using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF.CustomControls;
using System;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.WPF.CustomControls;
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
            editor.StateNames.AddRange(["5", "6"]);

            // The arrow buttons of a number box and the check boxes leave the keyboard where it is.
            UndoSteps.Check(editor,
                () => editor.AnimName = "Renamed",
                () => editor.StepState(1),
                () => editor.FrameRate = 2,
                () => editor.EndFrame = 7,
                () => editor.NextAnimation = 0,
                () => editor.NextFrame = 3,
                () => editor.StartVertVel = 1.5,
                () => editor.EndVertVel = 2.5,
                () => editor.StartHorVel = 3.5,
                () => editor.EndHorVel = 4.5,
                () => editor.BlendFrameCount = 9,
                () => editor.BBoxMinX = -500,
                () => editor.BBoxMinY = -501,
                () => editor.BBoxMinZ = -502,
                () => editor.BBoxMaxX = 500,
                () => editor.BBoxMaxY = 501,
                () => editor.BBoxMaxZ = 502,
                () => editor.RootPosY = true,
                () => editor.RootPosZ = true,
                () => editor.RootPosZ = false,
                () => editor.RootRotX = true);
        });
    }

    [TestMethod]
    public void TypingInOneField_IsOneStep()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () =>
            {
                editor.AnimName = "R";
                editor.AnimName = "Ru";
                editor.AnimName = "Run";
            },
            () =>
            {
                editor.BBoxMinX = -300;
                editor.BBoxMinX = -301;
                editor.BBoxMinX = -302;
            }));
    }

    [TestMethod]
    public void AnEditAfterAnotherStep_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () => editor.EndFrame = 2,
            () => editor.ResampleAnimationToFramerateCommand.Execute(null),
            () => editor.EndFrame = 1,
            () => editor.Editor.UpdateTransform(0, Vector3.Zero, new Vector3(300.0f, 0.0f, 0.0f)),
            () => editor.EndFrame = 3,
            () => editor.Editor.UpdateTransform(0, Vector3.Zero, new Vector3(600.0f, 0.0f, 0.0f))));
    }

    [TestMethod]
    public void AnEditAfterAnUndo_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            string before = editor.Editor.Describe();

            editor.EndFrame = 2;
            editor.UndoCommand.Execute(null);
            editor.EndFrame = 1;
            editor.UndoCommand.Execute(null);

            Assert.AreEqual(before, editor.Editor.Describe());
            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
        });
    }

    [TestMethod]
    public void TwoNumbersInTheSameBoxWithEnter_AreTwoSteps()
    {
        AnimationEditorInWindow.Run((editor, view, window) => UndoSteps.Check(editor,
            () => TypeWithEnter(view, window, "EndFrame", "2"),
            () => TypeWithEnter(view, window, "EndFrame", "3"),
            () => TypeWithEnter(view, window, "BBoxMaxX", "250"),
            () => TypeWithEnter(view, window, "BBoxMaxX", "260"),
            () => TypeWithEnter(view, window, "BlendFrameCount", "5"),
            () => TypeWithEnter(view, window, "BlendFrameCount", "6")), TRVersion.Game.TombEngine);
    }

    [TestMethod]
    public void TwoStatesThatArePickedOrTyped_AreTwoSteps()
    {
        AnimationEditorInWindow.Run((editor, _, _) => UndoSteps.Check(editor,
            () => editor.StateIdText = "7",
            () => editor.StateIdText = "8",
            () => editor.SelectedStateName = "9",
            () => editor.SelectedStateName = "10"));
    }

    [TestMethod]
    public void TheBoxOfAnotherFrame_IsAStepOfItsOwn()
    {
        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();

            UndoSteps.Check(editor,
                () => editor.BBoxMinX = -300,
                () =>
                {
                    timeline.Value = 1;
                    editor.BBoxMinX = -400;
                },
                () =>
                {
                    timeline.SelectionStart = 0;
                    timeline.SelectionEnd = 2;
                    editor.BBoxMinX = -500;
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
                () => editor.TranslationX = 300.0,
                () =>
                {
                    timeline.Value = 1;
                    editor.TranslationX = 400.0;
                },
                () =>
                {
                    timeline.SelectionStart = 0;
                    timeline.SelectionEnd = 2;
                    editor.TranslationX = 500.0;
                });
        });
    }

    [TestMethod]
    public void AnUndoOfANumber_KeepsTheKeyFrames_AndDropsWhatTheCommandsWindowOnlyShows()
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Select(1);
            editor.EndFrame = 3;

            string changed = editor.Editor.Describe();
            Animation keyFrames = editor.Editor.CurrentAnim.DirectXAnimation;

            editor.EditAnimCommands(null);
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
            editor.AnimName = "A";
            editor.BBoxMinX = -300;
            editor.SaveCommand.Execute(null);

            editor.BBoxMinX = -301;
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
            editor.SaveCommand.Execute(null);
            string saved = editor.Editor.Describe();

            editor.AnimName = "AB";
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
            editor.EndFrame = 2;
            editor.SaveCommand.Execute(null);
            Assert.IsFalse(editor.SaveCommand.CanExecute(null));

            editor.UndoCommand.Execute(null);
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));

            editor.SaveCommand.Execute(null);
            editor.RedoCommand.Execute(null);
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
            Assert.AreEqual(2.0, editor.EndFrame);
        });
    }

    private static IRelayCommand CommandOf(AnimationEditorWindowViewModel editor, string way) => way switch
    {
        "insert" => editor.InsertFramesAfterCurrentCommand,
        "delete" => editor.DeleteEveryNthFrameCommand,
        _ => editor.ResampleAnimationCommand
    };

    private static void Ask(IRelayCommand command, string number)
    {
        using var answer = new InputBoxAnswer(number);

        command.Execute(null);

        Assert.IsTrue(answer.WasAsked);
    }

    private static void TypeWithEnter(DependencyObject view, InputWindow window, string property, string text)
    {
        NumericUpDown box = InputWindow.Type(view, property, text);

        Assert.IsFalse(window.Press(Key.Enter));
        box.TextBox!.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
    }
}
