using System;
using System.Linq;
using TestSupport;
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

    private static void Run(Action<WadToolTestHost, WadSpriteSequence, SpriteSequenceEditorWindowViewModel> body)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            var sequence = wad.SpriteSequences.Values.First();
            using EditorSession session = host.OpenEditor(sequence.Id);

            body(host, sequence, new SpriteSequenceEditorWindowViewModel((WadObjectTarget)session.Target, sequence, new LocalizationService()));
        });
    }
}
