using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using TombLib;
using TombLib.LevelData;
using TombLib.Types;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The playback of the animation editor: the frames, the poses, the grid and the animations that it goes through, and what it leaves when it stops.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorPlaybackTests
{
    [TestMethod]
    public void OneAnimation_StartsAgainAtItsEnd()
        => Trace((editor, _, trace) =>
        {
            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(9);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));

            trace.Do("select an animation with velocities", () => editor.Select(1));
            trace.Do("play over the grid", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(7);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));

            editor.ViewOptions.SmoothAnimation = false;
            editor.ViewOptions.ScrollGrid = false;
            trace.Do("play without the smooth poses and the grid", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(4);
            trace.Do("select an animation while another one plays", () => editor.Select(0));
            trace.Play(3);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
        });

    [TestMethod]
    public void AChain_GoesThroughTheNextAnimations_AndBackToTheStart()
        => Trace((editor, timeline, trace) =>
        {
            timeline.SelectionStart = 1;
            timeline.SelectionEnd = 2;
            timeline.Value = 2;
            trace.Do("chain", () => editor.Playback.ChainPlayback = true);
            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(22);
            trace.Do("stop in another animation", () => editor.Playback.PlayCommand.Execute(null));
        }, TRVersion.Game.TombEngine);

    [TestMethod]
    public void AChain_GoesThroughAnimationsThatTheFilterHides()
        => Trace((editor, _, trace) =>
        {
            editor.Playback.ChainPlayback = true;
            editor.AnimationList.FilterText = "Stand";
            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(16);
            trace.Do("stop in a hidden animation", () => editor.Playback.PlayCommand.Execute(null));

            editor.Configuration.AnimationEditor_RewindAfterChainPlayback = false;
            trace.Do("play again", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(8);
            trace.Do("stop without going back", () => editor.Playback.PlayCommand.Execute(null));
        });

    [TestMethod]
    public void ABrokenChain_SaysWhatIsWrong()
        => Trace((editor, timeline, trace) =>
        {
            WadAnimation animation = editor.Editor.Animations[0].WadAnimation;
            editor.Playback.ChainPlayback = true;
            animation.NextFrame = 50;
            timeline.Value = 2;
            trace.Do("play into a frame that is not there", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(4);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));

            animation.NextAnimation = 9;
            timeline.Value = 3;
            trace.Do("play into an animation that is not there", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(3);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
        });

    [TestMethod]
    public void AChainThatStops_AfterEveryAnimationWasDeleted_StaysWhereItIs()
        => AnimationEditorInWindow.Run(static (editor, _, _) =>
        {
            editor.Playback.ChainPlayback = true;
            editor.Playback.PlayCommand.Execute(null);
            editor.ListTools.Delete([.. editor.Editor.Animations]);
            Assert.IsNull(editor.Editor.CurrentAnim);

            editor.Playback.PlayCommand.Execute(null);

            Assert.IsFalse(editor.Playback.IsPlaying);
        });

    [TestMethod]
    public void AnAnimationThatLeadsToItsEnd_GoesBackToTheCursor()
        => Trace((editor, timeline, trace) =>
        {
            WadAnimation animation = editor.Editor.Animations[0].WadAnimation;
            editor.Playback.ChainPlayback = true;
            animation.NextAnimation = 0;
            animation.NextFrame = 6;
            timeline.Value = 1;
            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(8);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
        });

    [TestMethod]
    public void AStateChange_WaitsForItsFrames_AndBlends()
        => Trace((editor, _, trace) =>
        {
            editor.Playback.ChainPlayback = true;
            editor.Select(1);
            Send(editor, nextAnimation: 0, nextFrame: 2);
            trace.Do("play after a state change that came too early", () => editor.Playback.PlayCommand.Execute(null));
            Send(editor, nextAnimation: 0, nextFrame: 2);
            trace.Play(9);

            foreach ((int animation, int frame, VectorInt2 range) in new[] { (7, 0, new VectorInt2(0, 1)), (0, 99, new VectorInt2(0, 1)), (0, 0, new VectorInt2(3, 2)), (0, 0, new VectorInt2(0, 60)), (0, -1, new VectorInt2(0, 1)) })
            {
                editor.Editor.Messenger.Send(new StateChangePlayedMessage(animation, frame, range, 3, BezierCurve2.Linear));
                trace.Play(1);
            }

            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
            Send(editor, nextAnimation: 2, nextFrame: 0);
            trace.Do("play after a state change that came too late", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(3);
            trace.Do("stop during nothing", () => editor.Playback.PlayCommand.Execute(null));
        }, TRVersion.Game.TombEngine);

    [TestMethod]
    public void StoppingABlend_EndsIt()
        => Trace((editor, _, trace) =>
        {
            editor.Playback.ChainPlayback = true;
            editor.Select(1);
            editor.Playback.PlayCommand.Execute(null);
            Send(editor, nextAnimation: 0, nextFrame: 2);
            trace.Play(3);
            trace.Do("a number that is typed while the pose is a blend", () => editor.KeyFrame.TranslationX = 99.0);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
            trace.Do("the number again", () => editor.KeyFrame.TranslationX = 98.0);
            trace.Do("play again", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(2);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
        }, TRVersion.Game.TombEngine);

    [TestMethod]
    public void TheHeightOfTheGrid_ComesBackAfterAWhile()
        => AnimationEditorInWindow.Run((editor, view, _) =>
        {
            using var trace = new AnimationEditorTrace(editor, view);
            WadAnimation animation = editor.Editor.Animations[0].WadAnimation;
            animation.NextAnimation = 0;
            editor.ViewOptions.RestoreGridHeight = true;
            editor.Playback.PlayCommand.Execute(null);
            trace.Panel.GridPosition = new Vector3(0.0f, 100.0f, 0.0f);
            List<float> heights = [];

            for (int i = 0; i < 90; i++)
            {
                AnimationPlaybackSteps.Advance(editor);
                heights.Add(trace.Panel.GridPosition.Y);
            }

            Assert.IsTrue(heights.Take(59).All(static height => height == 100.0f), "The grid waits two seconds.");
            Assert.IsTrue(heights[59] is < 100.0f and > 90.0f, "The grid starts to move.");
            CollectionAssert.AreEqual(heights.Skip(59).OrderDescending().ToArray(), heights.Skip(59).ToArray(), "The grid moves in one direction.");
            Assert.AreEqual(14, heights.Count(static height => height is < 100.0f and > 0.0f), "The way takes half a second.");
            Assert.AreEqual(0.0f, heights[^1]);

            editor.ViewOptions.RestoreGridHeight = false;
            trace.Panel.GridPosition = new Vector3(0.0f, 100.0f, 0.0f);

            for (int i = 0; i < 90; i++)
                AnimationPlaybackSteps.Advance(editor);

            Assert.AreEqual(100.0f, trace.Panel.GridPosition.Y);
        });

    [TestMethod]
    public void ALateTick_ShowsTheFramesThatAreMissing()
        => AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Playback.PlayCommand.Execute(null);

            Assert.AreEqual(0, Shown(-20));
            Assert.AreEqual(1, Shown(0));
            Assert.AreEqual(2, Shown(35));

            TimeSpan next = TimeSpan.Zero;
            Assert.AreEqual(3, Shown(10000), "The rest of a long pause is left out.");
            Assert.IsTrue(next.TotalMilliseconds is > 0.0 and <= 30.0, "The next frame waits for its time.");

            editor.Playback.ChainPlayback = true;
            Assert.AreEqual("Frame: 6 / 6   Keyframe: 3 / 3", editor.Timeline.StatusText);
            Assert.AreEqual(1, Shown(80), "No frame is made up for after another animation.");
            Assert.AreEqual(1, editor.Editor.CurrentAnim.Index);
            Assert.IsTrue(next.TotalMilliseconds is > 0.0 and <= 30.0, "The next frame waits for its time.");

            editor.Playback.PlayCommand.Execute(null);
            Assert.AreEqual(0, Shown(80), "Nothing plays.");

            int Shown(double late)
            {
                int animation = editor.Editor.CurrentAnim.Index;
                int before = Frame();
                next = AnimationPlaybackSteps.TickLate(editor, TimeSpan.FromMilliseconds(late));

                return editor.Editor.CurrentAnim.Index == animation ? Frame() - before : 1;
            }

            int Frame()
                => int.Parse(editor.Timeline.StatusText.Split(' ')[1]);
        });

    [TestMethod]
    public void AClickOnTheList_IsWhereTheChainGoesBackTo()
        => Trace((editor, timeline, trace) =>
        {
            editor.Playback.ChainPlayback = true;
            timeline.Value = 3;
            editor.Playback.PlayCommand.Execute(null);
            trace.Play(3);
            trace.Do("click", () =>
            {
                editor.Select(2);
                editor.AnimationList.OnClicked();
            });
            trace.Play(8);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
        });

    [TestMethod]
    public void TheClosedEditor_PlaysAndHearsNothing()
        => AnimationEditorInWindow.Run((editor, view, window) =>
        {
            editor.Playback.PlayCommand.Execute(null);
            editor.OnClosed();
            string status = editor.Timeline.StatusText;
            Thread.Sleep(100);
            InputWindow.Flush();
            Assert.AreEqual(status, editor.Timeline.StatusText, "The timer stopped.");

            window.Dispose();
            InputWindow.Flush();
            editor.SaveCommand.Execute(null);
            string title = editor.Title;
            string name = editor.Parameters.AnimName;

            editor.Editor.AnimationChanged(editor.Editor.Animations[2], focus: true);
            editor.Editor.UndoManager.PushAnimationChanged(editor.Editor, editor.Editor.Animations[0]);

            Assert.AreEqual(title, editor.Title);
            Assert.AreEqual(name, editor.Parameters.AnimName);
        });

    [TestMethod]
    public void ThePlayingEditor_AdvancesByItsClock()
        => AnimationEditorInWindow.Run((editor, _, _) =>
        {
            editor.Playback.PlayCommand.Execute(null);
            string status = editor.Timeline.StatusText;

            for (int i = 0; i < 100 && editor.Timeline.StatusText == status; i++)
            {
                Thread.Sleep(20);
                InputWindow.Flush();
            }

            Assert.AreNotEqual(status, editor.Timeline.StatusText);
            editor.Playback.PlayCommand.Execute(null);
        });

    private static void Trace(Action<AnimationEditorWindowViewModel, AnimationTrackBar, AnimationEditorTrace> body, TRVersion.Game gameVersion = TRVersion.Game.TR4, [CallerMemberName] string test = "")
        => AnimationEditorTrace.Run(body, gameVersion, nameof(AnimationEditorPlaybackTests) + "." + test);

    // A state change that applies from the second to the fourth frame, with a blend of three frames.
    private static void Send(AnimationEditorWindowViewModel editor, int nextAnimation, int nextFrame)
        => editor.Editor.Messenger.Send(new StateChangePlayedMessage(nextAnimation, nextFrame, new VectorInt2(2, 4), 3, BezierCurve2.EaseIn));
}
