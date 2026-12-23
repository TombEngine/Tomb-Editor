using CommunityToolkit.Mvvm.Input;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>Every change that a person makes to an animation in the window of the animation editor is one undo step.</summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationEditorUndoTests
{
    [TestMethod]
    [DataRow("insert", "0")]
    [DataRow("insert", "many")]
    [DataRow("delete", "1")]
    [DataRow("resample", "1")]
    public void ANumberThatIsRejected_LeavesNoUndoStepAndNoChange(string way, string number)
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            string before = editor.Editor.Describe();

            Ask(CommandOf(editor, way), number);

            Assert.IsFalse(editor.UndoCommand.CanExecute(null));
            Assert.IsFalse(editor.SaveCommand.CanExecute(null), "Nothing changed, so nothing is to save.");
            Assert.AreEqual(before, editor.Editor.Describe());
        });
    }

    [TestMethod]
    [DataRow("insert")]
    [DataRow("delete")]
    [DataRow("resample")]
    public void ANumberThatIsTaken_IsOneStep(string way)
    {
        AnimationEditorInWindow.Run((editor, _, _) =>
        {
            UndoSteps.Check(editor, () => Ask(CommandOf(editor, way), "2"));
            Assert.IsTrue(editor.SaveCommand.CanExecute(null));
        });
    }

    private static IRelayCommand CommandOf(AnimationEditorWindowViewModel editor, string way) => way switch
    {
        "insert" => editor.InsertFramesAfterCurrentCommand,
        "delete" => editor.DeleteEveryNthFrameCommand,
        _ => editor.ResampleAnimationCommand
    };

    private static void Ask(IRelayCommand command, string number)
    {
        using var answer = new InputBoxAnswer(number);

        command.Execute(null);

        Assert.IsTrue(answer.WasAsked);
    }
}
