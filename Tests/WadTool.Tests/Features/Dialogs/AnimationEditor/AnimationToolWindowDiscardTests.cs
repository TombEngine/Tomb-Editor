using CommunityToolkit.Mvvm.Messaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Editors;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Tests.Characterization;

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
