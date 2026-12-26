using CommunityToolkit.Mvvm.Messaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>
/// The anim commands and state changes windows of the animation editor leave the animation as it was when they close without an accepted change, and then do not report it as changed,
/// which would mark the animations unsaved.
/// </summary>
[TestClass]
public class AnimationToolWindowDiscardTests
{
    [TestMethod]
    public void ClosingTheAnimCommandsWindowWithoutAChange_ReportsNothing()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        (List<AnimationChangedMessage> changes, List<AnimCommandsPreviewedMessage> previews) = Record(editor);
        List<WadAnimCommand> commands = editor.Animations[1].WadAnimation.AnimCommands;
        WadAnimCommand[] before = [.. commands];
        var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[1]);

        window.RevertIfNotConfirmed();
        window.Detach();

        Assert.IsTrue(before.Length > 0, "The animation has commands.");
        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(0, previews.Count);
        Assert.IsTrue(before.SequenceEqual(commands, ReferenceEqualityComparer.Instance), "The commands are the same objects.");
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ClosingTheAnimCommandsWindowAfterAPreview_TakesThePreviewBack_AndReportsNoChange()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        (List<AnimationChangedMessage> changes, List<AnimCommandsPreviewedMessage> previews) = Record(editor);
        List<WadAnimCommand> commands = editor.Animations[1].WadAnimation.AnimCommands;
        WadAnimCommand[] before = [.. commands.Select(static command => command.Clone())];
        var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[1]);

        window.AddRowCommand.Execute(null);

        Assert.AreEqual(before.Length + 1, commands.Count, "The new command is previewed.");
        Assert.AreEqual(1, previews.Count);

        window.RevertIfNotConfirmed();
        window.Detach();

        CollectionAssert.AreEqual(before, commands);
        Assert.AreEqual(2, previews.Count, "The view draws the commands without the preview.");
        Assert.AreEqual(0, changes.Count);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AcceptingTheAnimCommandsWindow_IsOneUndoStep_AndReportsTheChange()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        (List<AnimationChangedMessage> changes, _) = Record(editor);
        List<WadAnimCommand> commands = editor.Animations[1].WadAnimation.AnimCommands;
        int before = commands.Count;
        var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[1]);

        window.AddRowCommand.Execute(null);
        window.ConfirmCommand.Execute(null);
        window.RevertIfNotConfirmed();
        window.Detach();

        Assert.AreEqual(before + 1, commands.Count);
        Assert.AreEqual(1, changes.Count);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    [DataRow("Cancel")]
    public void ClosingTheAnimCommandsWindowWithAChange_AsksWhetherToSaveIt(string button)
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            global::WadTool.AnimationEditor editor = Edit(scope);
            (List<AnimationChangedMessage> changes, _) = Record(editor);
            List<WadAnimCommand> commands = editor.Animations[1].WadAnimation.AnimCommands;
            int before = commands.Count;
            var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[1]);

            window.AddRowCommand.Execute(null);

            using var answer = new MessageBoxAnswer(button);
            bool closes = window.CanClose();

            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(button != "Cancel", closes);

            if (closes)
                window.RevertIfNotConfirmed();

            window.Detach();

            Assert.AreEqual(button == "No" ? before : before + 1, commands.Count);
            Assert.AreEqual(button == "Yes" ? 1 : 0, changes.Count);
            Assert.AreEqual(button == "Yes", editor.UndoManager.UndoPossible);
        });
    }

    [TestMethod]
    [DataRow("nothing")]
    [DataRow("cancel")]
    [DataRow("apply")]
    public void ClosingTheAnimCommandsWindowWithNothingLeftToSave_AsksNothing(string way)
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            global::WadTool.AnimationEditor editor = Edit(scope);
            var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[1]);
            using var answer = new MessageBoxAnswer("Cancel");

            if (way != "nothing")
                window.AddRowCommand.Execute(null);

            if (way == "cancel")
                window.CancelCommand.Execute(null);

            if (way == "apply")
                window.ApplyCommand.Execute(null);

            Assert.IsTrue(window.CanClose());
            Assert.IsNull(answer.Text);

            window.Detach();
        });
    }

    [TestMethod]
    public void TheAnimCommandsWindowSelectsTheFirstCommandOfAnotherAnimation()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        var window = new AnimCommandsEditorWindowViewModel(editor, editor.Animations[0]);

        editor.Messenger.Send(new CurrentAnimationChangedMessage(editor.Animations[0], editor.Animations[1]));

        Assert.IsTrue(window.Rows.Count > 0, "The animation has commands.");
        Assert.AreSame(window.Rows[0], window.SelectedRow);

        window.Detach();
    }

    [TestMethod]
    public void CancelingTheStateChangesWindowWithoutAChange_ReportsNothing()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        (List<AnimationChangedMessage> changes, _) = Record(editor);
        List<WadStateChange> states = editor.Animations[1].WadAnimation.StateChanges;
        WadStateChange[] before = [.. states];
        var window = new StateChangesEditorWindowViewModel(editor, editor.Animations[1], localizationService: new LocalizationService());

        window.CancelCommand.Execute(null);
        window.Detach();

        Assert.AreEqual(0, changes.Count);
        CollectionAssert.AreEqual(before, states);
    }

    [TestMethod]
    public void ANumberThatIsCommittedAfterAnUndoReplacedItsAnimation_LeavesTheUndoSteps()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        AnimationNode shown = editor.Animations[1];

        editor.UndoManager.PushAnimationChanged(editor, shown);
        shown.WadAnimation.Name = "Changed";

        var window = new StateChangesEditorWindowViewModel(editor, shown, localizationService: new LocalizationService());

        window.CommitRequested += () =>
        {
            window.Rows[0].StateId = 77;
            window.NotifyRowEdited();
        };

        editor.UndoManager.Undo();
        editor.Messenger.Send(new CurrentAnimationChangedMessage(shown, editor.Animations[1]));

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);
        Assert.IsFalse(editor.Animations[1].WadAnimation.StateChanges.Any(static state => state.StateId == 77));

        window.Detach();
    }

    [TestMethod]
    public void AcceptingTheAnimCommandsWindowOfADeletedAnimation_IsNoUndoStep()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        AnimationNode deleted = editor.Animations[1];
        int before = deleted.WadAnimation.AnimCommands.Count;
        var window = new AnimCommandsEditorWindowViewModel(editor, deleted);

        editor.Animations.Clear();
        window.AddRowCommand.Execute(null);
        window.ConfirmCommand.Execute(null);
        window.Detach();

        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.AreEqual(before, deleted.WadAnimation.AnimCommands.Count);
    }

    [TestMethod]
    public void SelectingAnotherAnimation_KeepsTheSavedStateChanges_AndTheOnesTheEditorChanged()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        AnimationNode first = editor.Animations[1];
        List<WadStateChange> states = first.WadAnimation.StateChanges;
        var window = new StateChangesEditorWindowViewModel(editor, first, localizationService: new LocalizationService());

        window.Rows[0].StateId = 77;
        window.ApplyCommand.Execute(null);

        // What a deletion or a split of the editor does to the links of the other animations.
        states[0].Dispatches[0].NextAnimation = 0;
        states[0].Dispatches[0].NextLowFrame = 3;
        editor.Messenger.Send(new CurrentAnimationChangedMessage(first, editor.Animations[0]));

        Assert.IsTrue(states.Any(static state => state.StateId == 77));
        Assert.AreEqual((ushort)3, states[0].Dispatches[0].NextLowFrame);

        window.Detach();
    }

    [TestMethod]
    public void StateChangesThatTheEditorChanged_AreShownAfterAReload_AndNotWrittenBackByASave()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        List<WadStateChange> states = editor.Animations[1].WadAnimation.StateChanges;
        var window = new StateChangesEditorWindowViewModel(editor, editor.Animations[1], localizationService: new LocalizationService());

        states[0].Dispatches[0].NextLowFrame = 3;
        window.Reload();
        window.ConfirmCommand.Execute(null);
        window.Detach();

        Assert.AreEqual((ushort)3, states[0].Dispatches[0].NextLowFrame);
    }

    [TestMethod]
    public void AnimCommandsThatTheEditorMoved_StayAfterAReload_WhenTheWindowClosesOrFollowsAnotherAnimation()
    {
        using var scope = new ToolScope();
        global::WadTool.AnimationEditor editor = Edit(scope);
        AnimationNode first = editor.Animations[1];
        List<WadAnimCommand> commands = first.WadAnimation.AnimCommands;
        var window = new AnimCommandsEditorWindowViewModel(editor, first);

        // What reversing and resampling the frames does to the commands.
        commands.ForEach(static command => command.Parameter1 += 5);
        WadAnimCommand[] moved = [.. commands.Select(static command => command.Clone())];
        window.Reload();
        editor.Messenger.Send(new CurrentAnimationChangedMessage(first, editor.Animations[0]));

        CollectionAssert.AreEqual(moved, commands);

        editor.Messenger.Send(new CurrentAnimationChangedMessage(editor.Animations[0], first));
        window.RevertIfNotConfirmed();
        window.Detach();

        CollectionAssert.AreEqual(moved, commands);
    }

    private static global::WadTool.AnimationEditor Edit(ToolScope scope)
    {
        scope.Wads.Destination = WadFixture.Create();

        return scope.EditAnimations(new WadMoveableId(35));
    }

    private static (List<AnimationChangedMessage> Changes, List<AnimCommandsPreviewedMessage> Previews) Record(global::WadTool.AnimationEditor editor)
    {
        var changes = new List<AnimationChangedMessage>();
        var previews = new List<AnimCommandsPreviewedMessage>();

        editor.Messenger.Register<List<AnimationChangedMessage>, AnimationChangedMessage>(changes, static (list, message) => list.Add(message));
        editor.Messenger.Register<List<AnimCommandsPreviewedMessage>, AnimCommandsPreviewedMessage>(previews, static (list, message) => list.Add(message));

        return (changes, previews);
    }
}
