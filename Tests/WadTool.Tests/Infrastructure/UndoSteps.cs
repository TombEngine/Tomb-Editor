using System;
using System.Collections.Generic;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Infrastructure;

/// <summary>Checks the undo steps of the animation editor against the animations between them.</summary>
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
    {
        List<string> states = [describe(editor)];

        for (int i = 0; i < edits.Length; i++)
        {
            edits[i]();
            states.Add(describe(editor));
            Assert.AreNotEqual(states[^2], states[^1], $"Edit {i} changed nothing.");
        }

        for (int round = 0; round < 2; round++)
        {
            for (int i = edits.Length - 1; i >= 0; i--)
            {
                editor.UndoCommand.Execute(null);
                Assert.AreEqual(states[i], describe(editor), $"Undo of edit {i}.");
            }

            Assert.IsFalse(editor.UndoCommand.CanExecute(null), "No step is left.");

            for (int i = 0; i < edits.Length; i++)
            {
                editor.RedoCommand.Execute(null);
                Assert.AreEqual(states[i + 1], describe(editor), $"Redo of edit {i}.");
            }
        }
    }
}
