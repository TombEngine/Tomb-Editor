using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.AnimationFixer;
using WadTool.Features.Dialogs.ReplaceAnimCommands;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The tools of the animations: what each does to the list, the current animation, the texts, the open tool windows and the undo stack.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorListTests
{
    [TestMethod]
    public void TheTools_ChangeTheList()
        => Trace((editor, timeline, trace) =>
        {
            int focused = 0;
            editor.ListTools.NameFocusRequested += (_, _) => focused++;
            trace.Do("paste nothing", () => editor.ListTools.PasteAnimationCommand.Execute(null));
            trace.Do("replace with nothing", () => editor.ListTools.ReplaceAnimationCommand.Execute(null));
            trace.Do("add", () => editor.ListTools.AddAnimationCommand.Execute(null));
            Assert.AreEqual(1, focused, "The name of the new animation is typed next.");
            trace.Do("name it", () => editor.Parameters.AnimName = " Fourth ");
            trace.Do("no name", () => editor.Parameters.AnimName = "  ");
            editor.Select(1);
            trace.Do("copy", () => editor.ListTools.CopyAnimationCommand.Execute(null));
            trace.Do("paste", () => editor.ListTools.PasteAnimationCommand.Execute(null));
            editor.Select(0);
            trace.Do("replace", () => editor.ListTools.ReplaceAnimationCommand.Execute(null));
            trace.Do("say no", () => Answer("No", "Do you really want to delete 'Walk - Copy'?", () => editor.ListTools.DeleteAnimationCommand.Execute(null)));
            trace.Do("delete", () => Answer("Yes", "Do you really want to delete 'Walk - Copy'?", () => editor.ListTools.DeleteAnimationCommand.Execute(null)));
            editor.Select(2);
            trace.Do("cut", () => Answer("Yes", "Do you really want to delete 'Fourth'?", () => editor.ListTools.CutAnimationCommand.Execute(null)));
            trace.Do("paste it", () => editor.ListTools.PasteAnimationCommand.Execute(null));
            Undo(editor, trace, 7);
        });

    [TestMethod]
    public void ASplit_NeedsAFrameBetweenTheEnds()
        => Trace((editor, timeline, trace) =>
        {
            editor.Select(1);
            trace.Do("at the start", () => editor.ListTools.SplitAnimationCommand.Execute(null));
            timeline.Value = 5;
            trace.Do("at the end", () => editor.ListTools.SplitAnimationCommand.Execute(null));
            timeline.Value = 2;
            trace.Do("between them", () => editor.ListTools.SplitAnimationCommand.Execute(null));
            editor.ListTools.AddAnimationCommand.Execute(null);
            trace.Do("one frame", () => editor.ListTools.SplitAnimationCommand.Execute(null));
            Undo(editor, trace, 2);
        });

    [TestMethod]
    public void NoAnimation_IsNothingToWorkOn()
        => Trace((editor, _, trace) =>
        {
            editor.ListTools.CopyAnimationCommand.Execute(null);
            trace.Do("delete all", () => editor.ListTools.Delete([.. editor.Editor.Animations]));

            foreach (var command in new[]
            {
                editor.ListTools.CutAnimationCommand, editor.ListTools.CopyAnimationCommand, editor.ListTools.PasteAnimationCommand, editor.ListTools.ReplaceAnimationCommand, editor.ListTools.SplitAnimationCommand, editor.ListTools.DeleteAnimationCommand,
                editor.ListTools.DeleteSelectedAnimationsCommand, editor.FrameTools.AddFrameCommand, editor.FrameTools.InsertFramesAfterCurrentCommand, editor.FrameTools.DeleteFrameCommand, editor.FrameTools.DeleteEveryNthFrameCommand, editor.FrameTools.CutFrameCommand,
                editor.FrameTools.CopyFrameCommand, editor.FrameTools.PasteFrameCommand, editor.FrameTools.InterpolateCommand, editor.FrameTools.ReverseCommand, editor.FrameTools.MirrorCommand, editor.FrameTools.ResampleAnimationCommand,
                editor.FrameTools.ResampleAnimationToFramerateCommand, editor.BoundingBox.CalcBoundingBoxCommand, editor.BoundingBox.ClearBoundingBoxCommand, editor.BoundingBox.GrowBoundingBoxCommand, editor.BoundingBox.CalculateCurrentFrameBoundingBoxCommand,
                editor.BoundingBox.DeleteCurrentFrameBoundingBoxCommand, editor.Files.ImportAnimationCommand, editor.Files.ExportAnimationCommand, editor.Files.BatchImportCommand, editor.Files.BatchExportAllCommand,
                editor.Files.BatchExportSelectedCommand, editor.Dialogs.FixAllAnimationsCommand, editor.Dialogs.FixCurrentAnimationCommand, editor.Dialogs.FixSelectedAnimationsCommand, editor.Dialogs.CreateAnimCommandCommand,
                editor.Dialogs.CreateStateChangeCommand, editor.Dialogs.EditAnimCommandsCommand, editor.Dialogs.EditStateChangesCommand, editor.Timeline.GotoEndCommand, editor.Timeline.GotoNextCommand, editor.Timeline.GotoPrevCommand, editor.Timeline.GotoStartCommand
            })
            {
                trace.Do("a tool", () => command.Execute(null));
            }

            trace.Do("play", () => editor.Playback.PlayCommand.Execute(null));
            trace.Play(1);
            trace.Do("stop", () => editor.Playback.PlayCommand.Execute(null));
            Undo(editor, trace, 1);
        });

    [TestMethod]
    public void AFile_IsExportedAndImported()
        => Trace((editor, timeline, trace) =>
        {
            string folder = Directory.CreateTempSubdirectory("wadtool-animations-").FullName;

            try
            {
                string file = Path.Combine(folder, "walk.anim");
                editor.Select(1);
                trace.Do("cancel the export", () => Browse(null, () => editor.Files.ExportAnimationCommand.Execute(null)));
                trace.Do("export", () => Browse(file, () => editor.Files.ExportAnimationCommand.Execute(null)));
                Assert.IsTrue(File.Exists(file));
                editor.Select(0);
                timeline.Value = 2;
                trace.Do("cancel the import", () => Browse(null, () => editor.Files.ImportAnimationCommand.Execute(null)));
                trace.Do("import", () => Browse(file, () => editor.Files.ImportAnimationCommand.Execute(null)));

                Assert.IsTrue(WadAnimationFiles.WriteXml(WadFixture.Animation("Short", frameRate: 1, state: 0, keyFrames: 2, boneCount: 3, nextAnimation: 0, nextFrame: 0), file));
                trace.Do("import other bones", () => Browse(file, () => editor.Files.ImportAnimationCommand.Execute(null)));
                File.WriteAllText(file, "nothing");
                trace.Do("import no animation", () => Browse(file, () => editor.Files.ImportAnimationCommand.Execute(null)));
                Undo(editor, trace, 1);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });

    [TestMethod]
    public void AFolder_IsImported()
        => Trace((editor, timeline, trace) =>
        {
            string folder = Directory.CreateTempSubdirectory("wadtool-animations-").FullName;

            try
            {
                trace.Do("import nothing", () => editor.Files.ImportFolder(folder));

                foreach (int number in new[] { 0, 4 })
                {
                    WadAnimation animation = WadFixture.Animation("Imported " + number, frameRate: 2, state: 1, keyFrames: 5, boneCount: 4, nextAnimation: 2, nextFrame: 1);
                    Assert.IsTrue(WadAnimationFiles.WriteXml(animation, Path.Combine(folder, WadAnimationFiles.GetExportName(number, animation.Name))));
                }

                timeline.Value = 3;
                trace.Do("import without the slots", () => Answer("No", null, () => editor.Files.ImportFolder(folder)));
                editor.Select(1);
                timeline.Value = 3;
                trace.Do("import with the slots", () => Answer("Yes", null, () => editor.Files.ImportFolder(folder)));
                Undo(editor, trace, 2);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });

    [TestMethod]
    public void TheFixer_RepairsTheAnimationsThatItIsFor()
        => Trace((editor, _, trace) =>
        {
            foreach (var node in editor.Editor.Animations)
                node.WadAnimation.EndFrame = 50;

            editor.Select(1);
            trace.Do("the current one", () => Fix(() => editor.Dialogs.FixCurrentAnimationCommand.Execute(null), isConfirmed: true));
            trace.Do("nothing to repair", () => Fix(() => editor.Dialogs.FixCurrentAnimationCommand.Execute(null), isConfirmed: true));
            trace.Do("cancel", () => Fix(() => editor.Dialogs.FixAllAnimationsCommand.Execute(null), isConfirmed: false));
            editor.Select(2);
            trace.Do("the selected ones", () => Fix(() => editor.Dialogs.FixSelectedAnimationsCommand.Execute(null), isConfirmed: true));
            trace.Do("all", () => Fix(() => editor.Dialogs.FixAllAnimationsCommand.Execute(null), isConfirmed: true));
            Undo(editor, trace, 3);
        });

    [TestMethod]
    public void TheCommandsThatAreReplaced_AreAChange()
        => Trace((editor, _, trace) =>
        {
            editor.Select(1);
            trace.Do("nothing found", () => Replace(static _ => { }));
            trace.Do("deleted", () => Replace(static dialog =>
            {
                dialog.FindAnimCommand.Type = WadAnimCommandType.EmptyHands;
                dialog.FindCommand.Execute(null);
                dialog.SelectAllCommand.Execute(null);
                dialog.DeleteCommand.Execute(null);
            }));
            Undo(editor, trace, 1);

            void Replace(Action<ReplaceAnimCommandsWindowViewModel> edit)
            {
                using var answer = new DialogAnswer<ReplaceAnimCommandsWindowViewModel>(dialog =>
                {
                    edit(dialog);
                    dialog.CloseCommand.Execute(null);
                });

                editor.Dialogs.FindReplaceAnimCommandsCommand.Execute(null);
                Assert.IsTrue(answer.WasAsked);
            }
        });

    [TestMethod]
    public void TheOpenToolWindows_FollowTheTools()
        => AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).First();
            EditorToolWindows tools = EditorToolWindows.Of(editor.Editor.Session);
            editor.Select(1);
            timeline.Value = 2;
            timeline.SelectionStart = 1;
            timeline.SelectionEnd = 3;

            editor.Dialogs.CreateAnimCommandCommand.Execute(null);
            var commands = tools.Find<AnimCommandsEditorWindowViewModel>()!;
            WadAnimCommand created = commands.Rows[^1].Command;
            Assert.AreEqual((WadAnimCommandType.PlaySound, (short)2), (created.Type, created.Parameter1));
            commands.ApplyCommand.Execute(null);

            editor.Dialogs.CreateStateChangeCommand.Execute(null);
            var changes = tools.Find<StateChangesEditorWindowViewModel>()!;
            Assert.AreEqual((1, 3), (changes.Rows[^1].LowFrame, changes.Rows[^1].HighFrame));

            // The windows of an animation are open once.
            editor.Dialogs.EditAnimCommandsCommand.Execute(null);
            editor.Dialogs.EditStateChangesCommand.Execute(null);
            editor.Dialogs.EditAnimCommands(editor.Editor.CurrentAnim.WadAnimation.AnimCommands[1]);
            Assert.AreSame(commands, tools.Find<AnimCommandsEditorWindowViewModel>());
            Assert.AreSame(changes, tools.Find<StateChangesEditorWindowViewModel>());
            Assert.AreEqual(commands.Rows[1], commands.SelectedRow);

            timeline.ResetSelection();
            editor.FrameTools.ReverseCommand.Execute(null);
            Assert.AreEqual(3, commands.Rows[^1].Command.Parameter1, "The sound moved with its frame.");
            CheckCommands();
            Assert.AreEqual(4, changes.Rows.Count, "The new state change is not in the animation yet.");

            foreach (var command in new[] { editor.ListTools.SplitAnimationCommand, editor.UndoCommand })
            {
                command.Execute(null);
                CheckCommands();
                Assert.AreEqual(editor.Editor.CurrentAnim.WadAnimation.StateChanges.Sum(static change => change.Dispatches.Count), changes.Rows.Count);
            }

            editor.OnClosed();
            Assert.IsNull(tools.Find<AnimCommandsEditorWindowViewModel>());
            Assert.IsNull(tools.Find<StateChangesEditorWindowViewModel>());

            void CheckCommands()
                => CollectionAssert.AreEqual(editor.Editor.CurrentAnim.WadAnimation.AnimCommands.Select(static command => command.ToString()).ToArray(), commands.Rows.Select(static row => row.Command.ToString()).ToArray());
        });

    private static void Trace(Action<AnimationEditorWindowViewModel, AnimationTrackBar, AnimationEditorTrace> body, [CallerMemberName] string test = "")
        => AnimationEditorTrace.Run(body, TRVersion.Game.TR4, nameof(AnimationEditorListTests) + "." + test);

    private static void Undo(AnimationEditorWindowViewModel editor, AnimationEditorTrace trace, int steps)
    {
        for (int i = 1; i <= steps; i++)
            trace.Do("undo " + i, () => editor.UndoCommand.Execute(null));

        trace.Do("redo", () => editor.RedoCommand.Execute(null));
    }

    private static void Answer(string button, string? question, Action action)
    {
        using var answer = new MessageBoxAnswer(button);

        action();
        Assert.IsNotNull(answer.Text);

        if (question is not null)
            Assert.AreEqual(question, answer.Text);
    }

    private static void Browse(string? path, Action action)
    {
        using var answer = new FileDialogAnswer(path);

        action();
        Assert.IsTrue(answer.WasAsked);
    }

    private static void Fix(Action action, bool isConfirmed)
    {
        using var warning = new MessageBoxAnswer("OK");
        using var answer = new DialogAnswer<AnimationFixerWindowViewModel>(fixer =>
        {
            fixer.FixEndFrame = true;

            if (isConfirmed)
                fixer.ConfirmCommand.Execute(null);
            else
                fixer.CancelCommand.Execute(null);
        });

        action();
        Assert.IsTrue(answer.WasAsked);
    }
}
