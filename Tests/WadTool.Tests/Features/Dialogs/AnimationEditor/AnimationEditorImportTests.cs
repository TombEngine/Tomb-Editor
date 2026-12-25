using System.IO;
using TestSupport;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>The import of the frames of an animation in the animation editor.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorImportTests
{
    [TestMethod]
    public void AnImportOfFramesOnlyKeepsEverythingElse_MovesTheLinks_AndIsOneStep()
        => AnimationEditorInWindow.Run(static (editor, _, _) =>
        {
            string folder = Directory.CreateTempSubdirectory("import-frames").FullName;

            try
            {
                // Jump has three key frames, and Walk leads to its frame 1.
                string path = Path.Combine(folder, "STAND.ANIM");
                var animations = editor.Editor.Animations;
                Assert.IsTrue(WadAnimationFiles.WriteXml(animations[0].WadAnimation, path));
                editor.Select(2);

                string before = editor.Editor.Describe();
                var old = animations[2].WadAnimation.Clone();
                using var file = new FileDialogAnswer(path);

                editor.Files.ImportFramesCommand.Execute(null);

                var changed = editor.Editor.GetSavedAnimation(animations[2]);

                Assert.IsTrue(file.WasAsked);
                Assert.AreEqual((4, 2), (changed.KeyFrames.Count, changed.FrameRate));
                Assert.AreEqual((old.Name, old.StateId, old.NextAnimation, old.NextFrame), (changed.Name, changed.StateId, changed.NextAnimation, changed.NextFrame));
                Assert.AreEqual((old.AnimCommands.Count, old.StateChanges.Count), (changed.AnimCommands.Count, changed.StateChanges.Count));

                string after = editor.Editor.Describe();
                editor.Editor.UndoManager.Undo();
                Assert.AreEqual(before, editor.Editor.Describe());
                editor.Editor.UndoManager.Redo();
                Assert.AreEqual(after, editor.Editor.Describe());
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        });
}
