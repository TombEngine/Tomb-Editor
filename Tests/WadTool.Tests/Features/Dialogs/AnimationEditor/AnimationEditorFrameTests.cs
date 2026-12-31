using System;
using System.Runtime.CompilerServices;
using TestSupport;
using TombLib.LevelData;
using TombLib.WPF.CustomControls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The tools of the key frames: what each does to the frames, the cursor, the selection, the texts and the undo stack.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorFrameTests
{
    [TestMethod]
    public void NewFrames_ComeBehindTheCursor()
        => Trace((editor, timeline, trace) =>
        {
            timeline.Value = 1;
            trace.Do("add a frame", () => editor.FrameTools.AddFrameCommand.Execute(null));
            trace.Do("add three frames", () => Type("3", () => editor.FrameTools.InsertFramesAfterCurrentCommand.Execute(null)));
            trace.Do("add no frame", () => Type("0", () => editor.FrameTools.InsertFramesAfterCurrentCommand.Execute(null)));
            trace.Do("cancel", () => Type(null, () => editor.FrameTools.InsertFramesAfterCurrentCommand.Execute(null)));
            Undo(editor, trace, 2);
        });

    [TestMethod]
    public void ADeletion_KeepsTheCursorOnItsFrame()
        => Trace((editor, timeline, trace) =>
        {
            editor.Select(1);
            trace.Do("delete nothing", () => editor.FrameTools.DeleteFrameCommand.Execute(null));
            Select(timeline, 1, 2, cursor: 4);
            trace.Do("say no", () => Answer("No", "Do you really want to delete frames 1-2?", () => editor.FrameTools.DeleteFrameCommand.Execute(null)));
            trace.Do("delete before the cursor", () => Answer("Yes", "Do you really want to delete frames 1-2?", () => editor.FrameTools.DeleteFrameCommand.Execute(null)));
            Select(timeline, 3, 3, cursor: 0);
            trace.Do("delete behind the cursor", () => Answer("Yes", "Do you really want to delete frame 0?", () => editor.FrameTools.DeleteFrameCommand.Execute(null)));
            Select(timeline, 0, 1, cursor: 1);
            trace.Do("delete at the cursor", () => Answer("Yes", "Do you really want to delete frames 0-1?", () => editor.FrameTools.DeleteFrameCommand.Execute(null)));
            Select(timeline, 0, 0, cursor: 0);
            trace.Do("delete the last frame", () => Answer("Yes", "Do you really want to delete frame 0?", () => editor.FrameTools.DeleteFrameCommand.Execute(null)));
            trace.Do("delete without frames", () => editor.FrameTools.DeleteFrameCommand.Execute(null));
            trace.Do("add a frame to none", () => editor.FrameTools.AddFrameCommand.Execute(null));
            Undo(editor, trace, 5);
        });

    [TestMethod]
    public void CopiedFrames_ArePastedAtTheCursorOrOverTheSelection()
        => Trace((editor, timeline, trace) =>
        {
            trace.Do("paste nothing", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            trace.Do("copy nothing", () => editor.FrameTools.CopyFrameCommand.Execute(null));
            Select(timeline, 1, 2, cursor: 2);
            trace.Do("copy", () => editor.FrameTools.CopyFrameCommand.Execute(null));
            timeline.ResetSelection();
            timeline.Value = 0;
            trace.Do("paste at the cursor", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            Select(timeline, 3, 5, cursor: 4);
            trace.Do("paste over the cursor", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            Select(timeline, 1, 1, cursor: 3);
            trace.Do("paste before the cursor", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            Select(timeline, 4, 4, cursor: 0);
            trace.Do("paste behind the cursor", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            Select(timeline, 1, 2, cursor: 5);
            trace.Do("cut", () => editor.FrameTools.CutFrameCommand.Execute(null));
            trace.Do("cut nothing", () => editor.FrameTools.CutFrameCommand.Execute(null));
            editor.Select(1);
            trace.Do("paste into another animation", () => editor.FrameTools.PasteFrameCommand.Execute(null));
            Undo(editor, trace, 6);
        });

    [TestMethod]
    public void EveryNthFrame_IsDeleted()
        => Trace((editor, timeline, trace) =>
        {
            editor.Select(1);
            timeline.Value = 5;
            trace.Do("every second", () => Type("2", () => editor.FrameTools.DeleteEveryNthFrameCommand.Execute(null)));
            trace.Do("every first", () => Type("1", () => editor.FrameTools.DeleteEveryNthFrameCommand.Execute(null)));
            trace.Do("no number", () => Type("x", () => editor.FrameTools.DeleteEveryNthFrameCommand.Execute(null)));
            trace.Do("cancel", () => Type(null, () => editor.FrameTools.DeleteEveryNthFrameCommand.Execute(null)));
            Undo(editor, trace, 1);
        });

    [TestMethod]
    public void AnInterpolation_ReplacesTheFramesBetween()
        => Trace((editor, timeline, trace) =>
        {
            trace.Do("nothing", () => editor.FrameTools.InterpolateCommand.Execute(null));
            Select(timeline, 0, 3, cursor: 0);
            trace.Do("one frame", () => Type("1", () => editor.FrameTools.InterpolateCommand.Execute(null)));
            Select(timeline, 0, 1, cursor: 0);
            trace.Do("no number is three", () => Type("x", () => editor.FrameTools.InterpolateCommand.Execute(null)));
            Select(timeline, 0, 1, cursor: 0);
            trace.Do("cancel", () => Type(null, () => editor.FrameTools.InterpolateCommand.Execute(null)));
            Select(timeline, 6, 6, cursor: 6);
            trace.Do("from the end to the start", () => Type("-2", () => editor.FrameTools.InterpolateCommand.Execute(null)));
            Undo(editor, trace, 3);
        });

    [TestMethod]
    public void AReversal_MovesTheCommandsToo()
        => Trace((editor, timeline, trace) =>
        {
            editor.Select(1);
            timeline.Value = 1;
            trace.Do("all frames", () => editor.FrameTools.ReverseCommand.Execute(null));
            Select(timeline, 2, 4, cursor: 3);
            trace.Do("some frames", () => editor.FrameTools.ReverseCommand.Execute(null));
            Undo(editor, trace, 2);
        });

    [TestMethod]
    public void AMirror_SwapsTheBones()
        => Trace((editor, timeline, trace) =>
        {
            timeline.ResetSelection();
            timeline.Value = 1;
            trace.Do("all frames", () => editor.FrameTools.MirrorCommand.Execute(null));
            Select(timeline, 1, 2, cursor: 3);
            trace.Do("some frames", () => editor.FrameTools.MirrorCommand.Execute(null));
            Undo(editor, trace, 2);
        });

    [TestMethod]
    public void AResampledAnimation_StartsAgain()
        => Trace((editor, timeline, trace) =>
        {
            editor.Select(1);
            timeline.Value = 4;
            trace.Do("twice as slow", () => Type("2", () => editor.FrameTools.ResampleAnimationCommand.Execute(null)));
            trace.Do("not at all", () => Type("1", () => editor.FrameTools.ResampleAnimationCommand.Execute(null)));
            trace.Do("cancel", () => Type(null, () => editor.FrameTools.ResampleAnimationCommand.Execute(null)));
            trace.Do("one key frame for a game frame already", () => editor.FrameTools.ResampleAnimationToFramerateCommand.Execute(null));
            Undo(editor, trace, 1);
            editor.Select(2);
            timeline.Value = 1;
            trace.Do("to the frame rate", () => editor.FrameTools.ResampleAnimationToFramerateCommand.Execute(null));
            Undo(editor, trace, 1);
        });

    [TestMethod]
    public void TheBoxes_AreCalculatedDeletedAndGrown()
        => Trace((editor, timeline, trace) =>
        {
            timeline.Value = 1;
            trace.Do("calculate the frame", () => editor.BoundingBox.CalculateCurrentFrameBoundingBoxCommand.Execute(null));
            trace.Do("delete it", () => editor.BoundingBox.DeleteCurrentFrameBoundingBoxCommand.Execute(null));
            trace.Do("calculate all", () => editor.BoundingBox.CalcBoundingBoxCommand.Execute(null));
            editor.Skeleton.Bones[0].Checked = false;
            editor.Skeleton.Bones[2].Checked = false;
            Select(timeline, 2, 3, cursor: 3);
            trace.Do("calculate some with two bones", () => editor.BoundingBox.CalcBoundingBoxCommand.Execute(null));
            trace.Do("grow by nothing", () => editor.BoundingBox.GrowBoundingBoxCommand.Execute(null));
            editor.BoundingBox.GrowX = 1.0;
            editor.BoundingBox.GrowY = 20.0;
            editor.BoundingBox.GrowZ = 300.0;
            trace.Do("grow some", () => editor.BoundingBox.GrowBoundingBoxCommand.Execute(null));
            timeline.ResetSelection();
            trace.Do("shrink all", () => editor.BoundingBox.ShrinkBoundingBoxCommand.Execute(null));
            Select(timeline, 0, 0, cursor: 3);
            trace.Do("delete some", () => editor.BoundingBox.ClearBoundingBoxCommand.Execute(null));
            timeline.ResetSelection();
            editor.Skeleton.Bones[1].Checked = false;
            editor.Skeleton.Bones[3].Checked = false;
            trace.Do("calculate without bones", () => editor.BoundingBox.CalcBoundingBoxCommand.Execute(null));
            Undo(editor, trace, 8);
        });

    [TestMethod]
    public void TheFieldsOfAKeyFrame_ChangeTheSelectedFrames()
        => Trace((editor, timeline, trace) =>
        {
            timeline.Value = 1;
            trace.Do("select a bone", () => editor.Skeleton.SelectedBoneItem = editor.Skeleton.Bones[2]);
            trace.Do("select its mesh", () => trace.Panel.SelectedMesh = trace.Panel.Model.Meshes[1]);
            trace.Do("turn it", () => editor.KeyFrame.RotationY = 33.0);
            trace.Do("turn it on", () => editor.KeyFrame.RotationY = 44.0);
            trace.Do("move", () => editor.KeyFrame.TranslationZ = 5.0);
            trace.Do("the gizmo", () => editor.ResetUndoCoalescing());
            Select(timeline, 1, 3, cursor: 2);
            trace.Do("grow the box of some", () => editor.KeyFrame.BBoxMaxY = 11.0);

            for (int mode = 1; mode < 7; mode++)
            {
                int index = mode;
                trace.Do("mode " + mode, () => editor.KeyFrame.TransformModeIndex = index);
                trace.Do("turn with mode " + mode, () => editor.KeyFrame.RotationX = index * 10.0);
            }

            trace.Do("clear the selections", editor.ClearSelections);
            Undo(editor, trace, 8);
        });

    private static void Trace(Action<AnimationEditorWindowViewModel, AnimationTrackBar, AnimationEditorTrace> body, [CallerMemberName] string test = "")
        => AnimationEditorTrace.Run(body, TRVersion.Game.TR4, nameof(AnimationEditorFrameTests) + "." + test);

    private static void Undo(AnimationEditorWindowViewModel editor, AnimationEditorTrace trace, int steps)
    {
        for (int i = 1; i <= steps; i++)
            trace.Do("undo " + i, () => editor.UndoCommand.Execute(null));

        trace.Do("redo", () => editor.RedoCommand.Execute(null));
    }

    private static void Select(AnimationTrackBar timeline, int start, int end, int cursor)
    {
        timeline.SelectionStart = start;
        timeline.SelectionEnd = end;
        timeline.Value = cursor;
    }

    private static void Answer(string button, string question, Action action)
    {
        using var answer = new MessageBoxAnswer(button);

        action();
        Assert.AreEqual(question, answer.Text);
    }

    // Types into the box that asks for a number, or cancels it.
    private static void Type(string? text, Action action)
    {
        using var answer = new InputBoxAnswer(text);

        action();
        Assert.IsTrue(answer.WasAsked);
    }
}
