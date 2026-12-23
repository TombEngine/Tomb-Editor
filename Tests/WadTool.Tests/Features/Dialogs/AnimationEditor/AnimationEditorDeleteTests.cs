using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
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
        Run((_, window) =>
        {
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

    [TestMethod]
    public void DeletingTheOnlyAnimationThatTheFilterShows_SelectsOneThatIsLeft()
    {
        Run((_, window) =>
        {
            var editor = window.Editor;
            AnimationNode deleted = editor.Animations[0];
            deleted.WadAnimation.Name = "TheOnlyMatch";
            window.FilterText = "TheOnlyMatch";
            window.ApplyFilterCommand.Execute(null);

            Assert.AreSame(deleted, window.Animations.Single().Node);

            // The view, which follows the selection, is not there.
            editor.CurrentAnim = deleted;

            window.DeleteAnimationCore(deleted);

            CollectionAssert.Contains(editor.Animations, window.SelectedAnim?.Node, "An edit of the deleted animation would come back over another one with the undo.");
            Assert.AreEqual(editor.Animations.Count, window.Animations.Count);
            Assert.AreEqual(string.Empty, window.FilterText);
        });
    }

    [TestMethod]
    public void TheOpenStateChangesWindowShowsTheLinksThatADeletionMoved()
    {
        Run((session, window) =>
        {
            var editor = window.Editor;
            AnimationNode shown = editor.Animations[1];
            shown.WadAnimation.StateChanges[0].Dispatches[0].NextAnimation = 2;
            var tool = new StateChangesEditorWindowViewModel(editor, shown, localizationService: new LocalizationService());
            EditorToolWindows.Of(session).Show(tool, owner: null);

            window.DeleteAnimationCore(editor.Animations[0]);

            Assert.AreEqual(1, shown.WadAnimation.StateChanges[0].Dispatches[0].NextAnimation);
            Assert.AreEqual(1, tool.Rows[0].NextAnimation);

            tool.Detach();
        });
    }

    // The editor without its window, whose tool windows are empty test views.
    private static void Run(Action<EditorSession, AnimationEditorWindowViewModel> body)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(registerDialogs: static catalog =>
                catalog.Locator.Register<StateChangesEditorWindowViewModel>(static () => new DialogView(), framed: false));
            host.Wads.Destination = WadFixture.Create();

            using EditorSession session = host.OpenEditor(new WadMoveableId(35));

            body(session, new AnimationEditorWindowViewModel(
                session,
                host.Session.Configuration,
                host.Provider.GetRequiredService<IReferenceLevelService>(),
                host.Provider.GetRequiredService<IMessenger>()));
        });
    }
}
