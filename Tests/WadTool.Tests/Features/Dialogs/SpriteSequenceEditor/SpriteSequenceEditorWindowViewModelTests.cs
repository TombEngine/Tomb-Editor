using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SpriteSequenceEditor;

/// <summary>Closing the sprite editor without OK: it asks what to do with an edit, and nothing when the sprites are as they were.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SpriteSequenceEditorWindowViewModelTests
{
    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    [DataRow("Cancel")]
    public void ClosingWithAnEditAsksWhetherToSaveIt(string button)
    {
        Run((host, sequence, editor) =>
        {
            int before = sequence.Sprites[0].Alignment.X0;
            editor.Sprites[0].AlignmentLeft = before - 10;

            using var answer = new MessageBoxAnswer(button);
            editor.CancelCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(button switch { "Yes" => true, "No" => false, _ => (bool?)null }, editor.DialogResult);
            Assert.AreEqual(button == "Yes" ? before - 10 : before, sequence.Sprites[0].Alignment.X0);
            Assert.AreEqual(button == "Yes", host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void ClosingWithoutAnEditAsksNothing()
    {
        Run((_, _, editor) =>
        {
            using var answer = new MessageBoxAnswer("Cancel");

            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text);
        });
    }

    [TestMethod]
    [DataRow(new[] { 0 }, 3, new[] { 1, 2, 0, 3 })]
    [DataRow(new[] { 3 }, 0, new[] { 3, 0, 1, 2 })]
    [DataRow(new[] { 2, 0 }, 4, new[] { 1, 3, 0, 2 })]
    [DataRow(new[] { 0, 2 }, 1, new[] { 0, 2, 1, 3 })]
    [DataRow(new[] { 1 }, 1, new[] { 0, 1, 2, 3 })]
    [DataRow(new[] { 1 }, 2, new[] { 0, 1, 2, 3 })]
    public void DraggedSpritesGoBeforeTheRowThatTheyAreDroppedOn(int[] dragged, int index, int[] expected)
    {
        Run((_, _, editor) =>
        {
            WadSprite sprite = editor.Sprites[0].Sprite;

            while (editor.Sprites.Count < 4)
                editor.Sprites.Add(new SpriteRowViewModel(sprite, editor.Sprites.Count, static _ => null!));

            SpriteRowViewModel[] rows = [.. editor.Sprites.Take(4)];

            while (editor.Sprites.Count > 4)
                editor.Sprites.RemoveAt(4);

            editor.MoveTo([.. dragged.Select(place => rows[place])], index);

            CollectionAssert.AreEqual(expected.Select(place => rows[place]).ToArray(), editor.Sprites);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, editor.Sprites.Select(static row => row.Index).ToArray(), "The rows are numbered again.");
        });
    }

    [TestMethod]
    public void EveryChangeOfTheSpritesIsOneStep()
    {
        Run((_, _, editor) =>
        {
            WadSprite sprite = editor.Sprites[0].Sprite;
            var other = new WadSprite { Texture = new WadTexture(ImageC.CreateNew(4, 4)) };

            UndoSteps.Check(editor.History.UndoCommand, editor.History.RedoCommand, () => Describe(editor),
                () => editor.AddSprites([sprite, sprite, other]),
                () => editor.MoveTo([editor.Sprites[0], editor.Sprites[2]], editor.Sprites.Count),
                () => editor.MoveUpCommand.Execute(new[] { editor.Sprites[2] }),
                () => editor.MoveDownCommand.Execute(new[] { editor.Sprites[0], editor.Sprites[1] }),
                () => editor.ReplaceSprite(editor.Sprites[1], other),
                () => Type(editor, 5, 6),
                () => editor.SelectedSprite!.AlignmentTop = 77,
                () => editor.RecalculateAlignmentCommand.Execute(null),
                () => Type(editor, 8),
                () => editor.DeleteCommand.Execute(new[] { editor.Sprites[0], editor.Sprites[2] }));
        });
    }

    [TestMethod]
    public void AnActionThatChangesNothing_LeavesNoStepAndKeepsTheRedo()
    {
        Run((_, _, editor) =>
        {
            editor.AddSprites([editor.Sprites[0].Sprite]);
            editor.History.UndoCommand.Execute(null);

            SpriteRowViewModel first = editor.Sprites[0];
            editor.MoveUpCommand.Execute(new[] { first });
            editor.MoveTo([first], 0);
            editor.MoveTo([first], 1);
            editor.ReplaceSprite(first, first.Sprite);
            first.AlignmentLeft = first.AlignmentLeft;

            Assert.IsFalse(editor.History.UndoCommand.CanExecute(null));
            Assert.IsTrue(editor.History.RedoCommand.CanExecute(null));
            Assert.IsTrue(editor.CanClose());
        });
    }

    [TestMethod]
    public void AnUndoSelectsTheSpritesThatWereSelected_AndSharesTheirImages()
    {
        Run((_, _, editor) =>
        {
            editor.AddSprites([editor.Sprites[0].Sprite, editor.Sprites[0].Sprite]);
            SpriteRowViewModel[] rows = [editor.Sprites[1], editor.Sprites[0]];
            IReadOnlyList<SpriteRowViewModel>? restored = null;
            editor.SelectionRestored += selected => restored = selected;
            editor.NoteSelection(rows);
            WadTexture image = rows[0].Sprite.Texture;

            editor.DeleteCommand.Execute(rows);
            editor.SelectedSprite = editor.Sprites[0];
            editor.History.UndoCommand.Execute(null);

            Assert.AreSame(rows[0], editor.SelectedSprite);
            CollectionAssert.AreEqual(rows, restored?.ToArray());
            Assert.AreSame(image, rows[0].Sprite.Texture);
        });
    }

    [TestMethod]
    public void TheDepthSettingOfTheAnimationEditorCountsHereToo_AndAnUndoneEditIsNoChange()
    {
        Run((_, _, editor) =>
        {
            int before = editor.Sprites[0].AlignmentLeft;

            Type(editor, before + 1);
            Type(editor, before + 2);
            Assert.IsFalse(editor.Sprites.Select(static row => row.Sprite.Alignment.X0).First() == before);

            editor.History.UndoCommand.Execute(null);
            Assert.IsFalse(editor.History.UndoCommand.CanExecute(null), "One step is kept.");
            Assert.AreEqual(before + 1, editor.Sprites[0].AlignmentLeft);

            editor.Sprites[0].AlignmentLeft = before;
            Assert.IsTrue(editor.CanClose(), "Nothing differs from the wad.");
        }, depth: 1);
    }

    // Types numbers into the left field of the selected sprite and leaves the field.
    private static void Type(SpriteSequenceEditorWindowViewModel editor, params int[] numbers)
    {
        foreach (int number in numbers)
            editor.SelectedSprite!.AlignmentLeft = number;

        editor.History.EndEdit();
    }

    private static string Describe(SpriteSequenceEditorWindowViewModel editor)
        => string.Join(Environment.NewLine, editor.Sprites.Select(static row => $"{row.Index} {row.Image.GetHashCode()} {row.Sprite.Alignment}"));

    private static void Run(Action<WadToolTestHost, WadSpriteSequence, SpriteSequenceEditorWindowViewModel> body, int depth = 30)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var sequence = wad.SpriteSequences.Values.First();
            host.Session.Configuration.AnimationEditor_UndoDepth = depth;
            using EditorSession session = host.OpenEditor(sequence.Id);

            body(host, sequence, new SpriteSequenceEditorWindowViewModel(session, sequence, new LocalizationService()));
        });
    }
}
