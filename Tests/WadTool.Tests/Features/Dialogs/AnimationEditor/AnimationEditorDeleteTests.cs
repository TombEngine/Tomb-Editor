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
using WadTool.Tests.Infrastructure;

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
            string before = editor.Describe();

            editor.UndoManager.PushAnimationChanged(editor, last);
            last.WadAnimation.Name = "Edited";
            string edited = editor.Describe();

            window.ListTools.Delete([editor.Animations[0]]);
            string deleted = editor.Describe();

            // As many animations as before the deletion, so only the count cannot tell that the step is of another list.
            window.ListTools.AddAnimationCommand.Execute(null);
            Assert.AreEqual(3, editor.Animations.Count);

            foreach (string expected in new[] { deleted, edited, before })
            {
                editor.UndoManager.Undo();
                Assert.AreEqual(expected, editor.Describe());
                CollectionAssert.AreEqual(Enumerable.Range(0, editor.Animations.Count).ToArray(), editor.Animations.Select(static node => node.Index).ToArray());
            }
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
            window.AnimationList.FilterText = "TheOnlyMatch";

            Assert.AreSame(deleted, window.AnimationList.Animations.Single().Node);

            // The view, which follows the selection, is not there.
            editor.CurrentAnim = deleted;

            window.ListTools.Delete([deleted]);

            CollectionAssert.Contains(editor.Animations, window.AnimationList.SelectedAnim?.Node, "An edit of the deleted animation would come back over another one with the undo.");
            Assert.AreEqual(editor.Animations.Count, window.AnimationList.Animations.Count);
            Assert.AreEqual(string.Empty, window.AnimationList.FilterText);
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

            window.ListTools.Delete([editor.Animations[0]]);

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
