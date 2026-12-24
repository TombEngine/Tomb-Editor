using System;
using System.Collections.Generic;
using System.Windows.Input;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Infrastructure;

/// <summary>Checks the undo steps of an editor against what it edits between them.</summary>
internal static class UndoSteps
{
    /// <summary>Runs edits and checks that each is one step: undo and redo go through the animations between them.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="edits">The edits, each of which changes something.</param>
    public static void Check(AnimationEditorWindowViewModel editor, params Action[] edits)
        => Check(editor, static editor => editor.Editor.Describe(), edits);

    /// <summary>Runs edits and checks that each is one step.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="describe">Describes what a step puts back.</param>
    /// <param name="edits">The edits, each of which changes something.</param>
    public static void Check(AnimationEditorWindowViewModel editor, Func<AnimationEditorWindowViewModel, string> describe, params Action[] edits)
        => Check(editor.UndoCommand, editor.RedoCommand, () => describe(editor), edits);

    /// <summary>Runs edits and checks that each is one step.</summary>
    /// <param name="undo">The undo of the editor, which has no step yet.</param>
    /// <param name="redo">The redo of the editor.</param>
    /// <param name="describe">Describes what a step puts back.</param>
    /// <param name="edits">The edits, each of which changes something.</param>
    public static void Check(ICommand undo, ICommand redo, Func<string> describe, params Action[] edits)
    {
        List<string> states = [describe()];

        for (int i = 0; i < edits.Length; i++)
        {
            edits[i]();
            states.Add(describe());
            Assert.AreNotEqual(states[^2], states[^1], $"Edit {i} changed nothing.");
        }

        for (int round = 0; round < 2; round++)
        {
            for (int i = edits.Length - 1; i >= 0; i--)
            {
                undo.Execute(null);
                Assert.AreEqual(states[i], describe(), $"Undo of edit {i}.");
            }

            Assert.IsFalse(undo.CanExecute(null), "No step is left.");

            for (int i = 0; i < edits.Length; i++)
            {
                redo.Execute(null);
                Assert.AreEqual(states[i + 1], describe(), $"Redo of edit {i}.");
            }
        }
    }
}
