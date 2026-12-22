using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Linq;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>Deleting an animation of the animation editor moves the ones behind it, which the undo steps and the open tool windows have to follow.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorDeleteTests
{
    [TestMethod]
    public void AnUndoStepFromBeforeADeletion_NeverOverwritesAnotherAnimation()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();

            using EditorSession session = host.OpenEditor(new WadMoveableId(35));
            var window = new AnimationEditorWindowViewModel(
                session,
                host.Session.Configuration,
                host.Provider.GetRequiredService<IReferenceLevelService>(),
                host.Provider.GetRequiredService<IMessenger>());
            var editor = window.Editor;
            AnimationNode last = editor.Animations[^1];

            editor.UndoManager.PushAnimationChanged(editor, last);
            window.DeleteAnimationCore(editor.Animations[0]);

            // As many animations as before the deletion, so only the count cannot tell that the step is of another list.
            var added = new AnimationNode(new WadAnimation { Name = "Added" }, new Animation(), editor.Animations.Count);
            editor.Animations.Add(added);

            editor.UndoManager.Undo();

            Assert.AreSame(added, editor.Animations[^1]);
            Assert.AreSame(last, editor.Animations[^2]);
            CollectionAssert.AreEqual(Enumerable.Range(0, editor.Animations.Count).ToArray(), editor.Animations.Select(static node => node.Index).ToArray());
        });
    }
}
