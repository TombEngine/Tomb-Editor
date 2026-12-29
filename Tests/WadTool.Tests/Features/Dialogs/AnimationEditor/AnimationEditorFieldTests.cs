using AvalonDock;
using AvalonDock.Layout;
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Input;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.CustomControls;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The fields, the switches and the shortcut keys of the animation editor.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorFieldTests
{
    [TestMethod]
    public void TheParameters_AreReadAndWritten()
        => AnimationEditorTrace.Run(static (editor, timeline, trace) =>
        {
            editor.Select(1);
            timeline.Value = 2;
            trace.Do("name", () => editor.Parameters.AnimName = "Renamed");
            trace.Do("frame rate", () => editor.Parameters.FrameRate = 3);
            trace.Do("frame rate on", () => editor.Parameters.FrameRate = 2);
            trace.Do("no frame rate", () => editor.Parameters.FrameRate = 0);
            trace.Do("end frame", () => editor.Parameters.EndFrame = 4);
            trace.Do("next animation", () => editor.Parameters.NextAnimation = 7);
            trace.Do("next frame", () => editor.Parameters.NextFrame = 8);
            trace.Do("velocities", () =>
            {
                editor.Parameters.StartVertVel = 1.5;
                editor.Parameters.EndVertVel = 2.5;
                editor.Parameters.StartHorVel = 3.5;
                editor.Parameters.EndHorVel = 4.5;
            });
            trace.Do("state by number", () => editor.Parameters.StateIdText = "3");
            trace.Do("the same state", () => editor.Parameters.StateIdText = "3");
            trace.Do("no state", () => editor.Parameters.StateIdText = "no such state");
            trace.Do("state by name", () => editor.Parameters.SelectedStateName = editor.Parameters.StateNames.FirstOrDefault() ?? "5");
            trace.Do("states by the wheel", () => editor.Parameters.StepState(1));
            trace.Do("blend", () => editor.Parameters.BlendFrameCount = 6);
            trace.Do("curve", () => editor.Parameters.BlendPresetIndex = 1);
            trace.Do("root motion", () => editor.Parameters.RootPosY = true);
            trace.Do("root motion off", () => editor.Parameters.RootPosY = false);
            trace.Do("another animation", () => editor.Select(0));

            for (int i = 0; editor.UndoCommand.CanExecute(null); i++)
                trace.Do("undo " + i, () => editor.UndoCommand.Execute(null));

            trace.Do("redo", () => editor.RedoCommand.Execute(null));
        }, TRVersion.Game.TombEngine, nameof(AnimationEditorFieldTests) + "." + nameof(TheParameters_AreReadAndWritten));

    [TestMethod]
    public void TheListFilter_AndTheClosedLists_ShowWhatIsThere()
        => AnimationEditorTrace.Run(static (editor, timeline, trace) =>
        {
            timeline.Value = 1;
            trace.Do("filter", () => editor.AnimationList.FilterText = "a");
            trace.Do("filter the current one away", () => editor.AnimationList.FilterText = "Walk");
            trace.Do("edit the hidden one", () => editor.Parameters.AnimName = "Hidden");
            trace.Do("select", () => editor.Select(1));
            trace.Do("undo shows the hidden one", () => editor.UndoCommand.Execute(null));
            trace.Do("clear the selection", () => editor.AnimationList.SelectedAnim = null);
            trace.Do("save", () => editor.SaveCommand.Execute(null));
            trace.Do("undo nothing", () => editor.Editor.UndoManager.Undo());
        }, TRVersion.Game.TR4, nameof(AnimationEditorFieldTests) + "." + nameof(TheListFilter_AndTheClosedLists_ShowWhatIsThere));

    [TestMethod]
    public void TheSwitches_AreStoredInTheConfiguration_AndReadFromIt()
        => AnimationEditorInWindow.Run(static (editor, _, _) =>
        {
            Configuration configuration = editor.Configuration;

            foreach (bool value in new[] { false, true, false })
            {
                editor.ViewOptions.ScrollGrid = value;
                editor.ViewOptions.RestoreGridHeight = !value;
                editor.ViewOptions.SmoothAnimation = value;
                editor.ViewOptions.ShowGizmo = !value;
                editor.ViewOptions.ArrowsFollowObject = value;
                editor.ViewOptions.ShowGrid = value;
                editor.ViewOptions.ShowCollisionBox = !value;
                editor.ViewOptions.ShowSkin = value;
                editor.Playback.ChainPlayback = !value;

                Assert.AreEqual((value, !value, value, !value), (configuration.AnimationEditor_ScrollGrid, configuration.AnimationEditor_RecoverGridAfterPositionChange,
                    configuration.AnimationEditor_SmoothAnimation, configuration.AnimationEditor_ShowGizmo));
                Assert.AreEqual(value, configuration.Gizmo_ArrowsFollowObject);
                Assert.AreEqual((value, !value, value, !value), (configuration.AnimationEditor_ShowGrid, configuration.AnimationEditor_ShowCollisionBox,
                    configuration.AnimationEditor_ShowSkin, configuration.AnimationEditor_ChainPlayback));
            }

            Assert.IsFalse(editor.SaveCommand.CanExecute(null), "A switch is no change of the animations.");

            // The engine of the wad has no liquids that a sound can play in.
            configuration.AnimationEditor_SoundPreviewType = SoundPreviewType.Quicksand;

            var second = new AnimationEditorWindowViewModel(editor.Editor.Session, configuration, editor.Editor.ReferenceLevel, editor.Editor.Messenger);
            using var panel = new PanelRenderingAnimationEditor();
            AnimationEditorInWindow.GiveModel(panel, second);
            second.AttachControls(panel, new AnimationTrackBar(), new BezierCurveEditor());

            Assert.AreEqual((false, true, false, true), (second.ViewOptions.ScrollGrid, second.ViewOptions.RestoreGridHeight, second.ViewOptions.SmoothAnimation, second.ViewOptions.ShowGizmo));
            Assert.AreEqual((false, true, false, true), (second.ViewOptions.ShowGrid, second.ViewOptions.ShowCollisionBox, second.ViewOptions.ShowSkin, second.Playback.ChainPlayback));
            Assert.AreEqual((SoundPreviewType.Land, "Land"), (configuration.AnimationEditor_SoundPreviewType, second.Sounds.SoundConditionLabel));
            second.Detach();
        });

    [TestMethod]
    public void TheSoundPreview_NeedsAReferenceLevel()
        => AnimationEditorTrace.Run(static (editor, _, trace) =>
        {
            var levels = (ReferenceLevelService)editor.Editor.ReferenceLevel;
            editor.Configuration.AnimationEditor_SoundPreview = true;
            trace.Do("no level", () => { });
            trace.Do("a level", () => levels.Replace(Level.CreateSimpleLevel()));
            Assert.AreSame(levels.Level, trace.Panel.Level);
            trace.Do("condition", () => editor.Sounds.CycleSoundConditionCommand.Execute(null));
            trace.Do("condition again", () => editor.Sounds.CycleSoundConditionCommand.Execute(null));
            Assert.AreEqual(SoundPreviewType.Water, editor.Configuration.AnimationEditor_SoundPreviewType);
            trace.Do("condition once more", () => editor.Sounds.CycleSoundConditionCommand.Execute(null));

            // The third frame of this animation plays a sound that the level does not have.
            editor.Select(1);
            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(4);
            trace.Do("no sounds", () => editor.Sounds.ToggleSoundCommand.Execute(null));
            Assert.IsFalse(editor.Configuration.AnimationEditor_SoundPreview);
            trace.Play(6);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
            trace.Do("sounds", () => editor.Sounds.ToggleSoundCommand.Execute(null));
            trace.Do("no level any more", () => levels.Replace(null));
        }, TRVersion.Game.TR4, nameof(AnimationEditorFieldTests) + "." + nameof(TheSoundPreview_NeedsAReferenceLevel));

    [TestMethod]
    public void TheTitleOfTheTransformPanel_NamesTheBone()
        => AnimationEditorInWindow.Run(static (editor, view, _) =>
        {
            LayoutAnchorable panel = ((DockingManager)view.FindName("dockManager")).Layout.Descendents().OfType<LayoutAnchorable>().Single(static panel => panel.ContentId == "transform");

            Assert.AreEqual("Transform (Root)", panel.Title);
            editor.Skeleton.SelectedBoneItem = editor.Skeleton.Bones[3];
            Assert.AreEqual("Transform (ArmRight)", panel.Title);
        });

    [TestMethod]
    public void AClickInTheView_SelectsTheBone_AndEndsTheEdit()
        => AnimationEditorTrace.Run(static (editor, _, trace) =>
        {
            trace.Do("turn the root", () => editor.KeyFrame.RotationY = 10.0);
            trace.Do("click on a mesh", () => Pick(2));
            Assert.AreSame(editor.Skeleton.Bones[2], editor.Skeleton.SelectedBoneItem);
            trace.Do("turn it", () => editor.KeyFrame.RotationY = 20.0);
            trace.Do("click beside the meshes", () => Pick(-1));
            Assert.IsNull(editor.Skeleton.SelectedBoneItem);
            trace.Do("undo", () => editor.UndoCommand.Execute(null));
            trace.Do("undo the other one", () => editor.UndoCommand.Execute(null));
            trace.Do("save", () => editor.SaveCommand.Execute(null));
            trace.Do("grab the gizmo", () => Raise(nameof(trace.Panel.GizmoPicked), EventArgs.Empty));

            void Pick(int mesh)
            {
                trace.Panel.SelectedMesh = mesh < 0 ? null : trace.Panel.Model.Meshes[mesh];
                Raise(nameof(trace.Panel.MeshSelected), new AnimationMeshSelectedEventArgs(trace.Panel.Model, trace.Panel.SelectedMesh));
            }

            // The view raises its events for the mouse, which needs a picture to hit something.
            void Raise(string name, EventArgs args)
                => ((Delegate)typeof(PanelRenderingAnimationEditor).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(trace.Panel)!).DynamicInvoke(trace.Panel, args);
        }, TRVersion.Game.TR4, nameof(AnimationEditorFieldTests) + "." + nameof(AClickInTheView_SelectsTheBone_AndEndsTheEdit));

    [TestMethod]
    public void TheShortcutKeys_RunTheirCommands()
        => AnimationEditorInWindow.Run(static (editor, view, window) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();
            global::WadTool.AnimationEditor model = editor.Editor;
            editor.Select(1);
            InputWindow.Focus(timeline);

            Press(Key.Down);
            Assert.AreEqual(5, timeline.Value);
            Press(Key.Right);
            Assert.AreEqual(0, timeline.Value);
            Press(Key.Left);
            Assert.AreEqual(5, timeline.Value);
            Press(Key.Up);
            Assert.AreEqual(0, timeline.Value);

            Press(Key.Right);
            Press(Key.I);
            Press(Key.Right);
            Press(Key.O);
            Assert.AreEqual(new VectorInt2(1, 2), timeline.Selection);
            Assert.AreEqual(new VectorInt2(1, 2), model.Selection);

            Press(Key.C, ModifierKeys.Control);
            Press(Key.X, ModifierKeys.Control);
            Assert.AreEqual(4, model.CurrentAnim.DirectXAnimation.KeyFrames.Count);
            Press(Key.V, ModifierKeys.Control);
            Assert.AreEqual(6, model.CurrentAnim.DirectXAnimation.KeyFrames.Count);
            Press(Key.Z, ModifierKeys.Control);
            Press(Key.Z, ModifierKeys.Control);
            Press(Key.Y, ModifierKeys.Control);
            Assert.AreEqual(4, model.CurrentAnim.DirectXAnimation.KeyFrames.Count);
            Press(Key.S, ModifierKeys.Control);
            Assert.AreEqual(4, model.Moveable.Animations[1].KeyFrames.Count);
            Assert.IsFalse(editor.SaveCommand.CanExecute(null));

            Press(Key.A, ModifierKeys.Control);
            Assert.AreEqual(new VectorInt2(0, 3), timeline.Selection);

            using (var answer = new InputBoxAnswer("1"))
                Press(Key.I, ModifierKeys.Control);

            Assert.AreEqual(3, model.CurrentAnim.DirectXAnimation.KeyFrames.Count);
            InputWindow.Focus(timeline);
            Press(Key.A, ModifierKeys.Control);

            using (var answer = new MessageBoxAnswer("Yes"))
                Press(Key.Delete);

            Assert.AreEqual(0, model.CurrentAnim.DirectXAnimation.KeyFrames.Count);
            InputWindow.Focus(timeline);
            Press(Key.Z, ModifierKeys.Control);
            editor.Skeleton.SelectedBoneItem = editor.Skeleton.Bones[1];
            Press(Key.Escape);
            Assert.IsNull(editor.Skeleton.SelectedBoneItem);
            Assert.IsTrue(timeline.SelectionIsEmpty);
            Press(Key.Space);
            Assert.IsTrue(editor.Playback.IsPlaying);
            Press(Key.Space);
            Assert.IsFalse(editor.Playback.IsPlaying);

            void Press(Key key, ModifierKeys modifiers = ModifierKeys.None)
            {
                if (modifiers == ModifierKeys.None)
                    Assert.IsTrue(window.Press(key), key.ToString());
                else
                    InputWindow.Hold(modifiers, () => Assert.IsTrue(window.Press(key, modifiers), modifiers + " " + key));
            }
        });

    [TestMethod]
    public void TheTimeline_HasTheCommandsOfItsMenuAndItsButtons()
        => AnimationEditorTrace.Run(static (editor, timeline, trace) =>
        {
            editor.Select(1);
            trace.Do("end", () => editor.Timeline.GotoEndCommand.Execute(null));
            trace.Do("behind the end", () => editor.Timeline.GotoNextCommand.Execute(null));
            trace.Do("back", () => editor.Timeline.GotoPrevCommand.Execute(null));
            trace.Do("mark out", () => editor.Timeline.MarkOutCommand.Execute(null));
            trace.Do("back again", () => editor.Timeline.GotoPrevCommand.Execute(null));
            trace.Do("mark in", () => editor.Timeline.MarkInCommand.Execute(null));
            trace.Do("start", () => editor.Timeline.GotoStartCommand.Execute(null));
            trace.Do("before the start", () => editor.Timeline.GotoPrevCommand.Execute(null));
            trace.Do("next", () => editor.Timeline.GotoNextCommand.Execute(null));
            trace.Do("select all", () => editor.Timeline.SelectAllCommand.Execute(null));
            trace.Do("select nothing", () => editor.Timeline.ClearSelectionCommand.Execute(null));
            trace.Do("around", () => editor.Timeline.StepFrameLooping(false));
        }, TRVersion.Game.TR4, nameof(AnimationEditorFieldTests) + "." + nameof(TheTimeline_HasTheCommandsOfItsMenuAndItsButtons));
}
