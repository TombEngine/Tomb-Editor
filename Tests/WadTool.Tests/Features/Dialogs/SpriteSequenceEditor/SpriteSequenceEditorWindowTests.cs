using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SpriteSequenceEditor;

/// <summary>The rows of the sprite list under the mouse: where dragged rows go, and which press drags at all.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SpriteSequenceEditorWindowTests
{
    [TestMethod]
    public void RowsGoWhereTheyAreDropped()
    {
        Run((_, grid, editor) =>
        {
            SpriteRowViewModel[] rows = [.. editor.Sprites];

            Drop(grid, 2, 0.25, rows[0]);
            CollectionAssert.AreEqual(new[] { rows[1], rows[0], rows[2] }, editor.Sprites.Take(3).ToArray(), "The upper half of a row is the place before it.");

            Drop(grid, 2, 0.75, rows[1]);
            CollectionAssert.AreEqual(new[] { rows[0], rows[2], rows[1] }, editor.Sprites.Take(3).ToArray(), "The lower half of a row is the place after it.");
        });
    }

    [TestMethod]
    public void RowsThatAreDroppedBelowTheRowsOnScreen_GoAfterTheLastOneOfThem()
    {
        Run((_, grid, editor) =>
        {
            int last = Enumerable.Range(0, grid.Items.Count).Last(index => grid.ItemContainerGenerator.ContainerFromIndex(index) is not null);
            Assert.IsTrue(last < grid.Items.Count - 1, "The list is longer than its grid.");
            SpriteRowViewModel dragged = editor.Sprites[0];
            SpriteRowViewModel shown = editor.Sprites[last];

            Drop(grid, last, 0.75, dragged);

            Assert.AreEqual(editor.Sprites.IndexOf(shown) + 1, editor.Sprites.IndexOf(dragged));
        });
    }

    [TestMethod]
    public void OnlyAPressWithoutAModifierDrags_UntilTheButtonIsReleased()
    {
        Run((view, grid, editor) =>
        {
            DependencyObject cell = InputWindow.Find<DataGridCell>(RowAt(grid, 1)).First();

            Press(cell, Mouse.PreviewMouseDownEvent);
            CollectionAssert.AreEqual(new[] { editor.Sprites[1] }, DragRows(view));

            Press(cell, Mouse.PreviewMouseUpEvent);
            Assert.IsNull(DragRows(view));

            foreach (ModifierKeys modifier in new[] { ModifierKeys.Control, ModifierKeys.Shift })
            {
                InputWindow.Hold(modifier, () => Press(cell, Mouse.PreviewMouseDownEvent));
                Assert.IsNull(DragRows(view), "The press changes the selection, and a small movement does not take it back.");
            }
        });
    }

    [TestMethod]
    public void TheUndoKeysWorkFromTheListAndFromANumberThatIsTyped()
    {
        Run((view, grid, editor, window) =>
        {
            editor.MoveTo([editor.Sprites[0]], 2);
            editor.MoveTo([editor.Sprites[0]], 2);
            SpriteRowViewModel[] moved = [.. editor.Sprites];

            InputWindow.Focus(grid);
            grid.SelectedItem = editor.Sprites[3];
            grid.SelectedItems.Add(editor.Sprites[5]);
            InputWindow.Flush();
            editor.DeleteCommand.Execute(grid.SelectedItems);
            Assert.AreEqual(58, editor.Sprites.Count);

            window.Press(Key.Z, ModifierKeys.Control);
            CollectionAssert.AreEqual(moved, editor.Sprites);
            CollectionAssert.AreEquivalent(new[] { moved[3], moved[5] }, grid.SelectedItems);

            // The number that is typed is a change, which the key takes back first.
            int before = editor.SelectedSprite!.AlignmentTop;
            InputWindow.Type(view, "SelectedSprite.AlignmentTop", (before + 5).ToString());
            window.Press(Key.Z, ModifierKeys.Control);
            Assert.AreEqual(before, editor.SelectedSprite.AlignmentTop);
            CollectionAssert.AreEqual(moved, editor.Sprites);

            window.Press(Key.Y, ModifierKeys.Control);
            Assert.AreEqual(before + 5, editor.SelectedSprite.AlignmentTop);
        });
    }

    [TestMethod]
    public void EachFieldThatIsLeftIsAStep()
    {
        Run((view, grid, editor, window) =>
        {
            SpriteRowViewModel sprite = editor.Sprites[0];
            int before = sprite.AlignmentLeft;

            window.TypeAndEnter(view, "SelectedSprite.AlignmentLeft", (before + 5).ToString());
            InputWindow.Type(view, "SelectedSprite.AlignmentLeft", (before + 6).ToString());
            InputWindow.Focus(grid);

            editor.History.UndoCommand.Execute(null);
            Assert.AreEqual(before + 5, sprite.AlignmentLeft);

            editor.History.UndoCommand.Execute(null);
            Assert.AreEqual(before, sprite.AlignmentLeft);
            Assert.IsFalse(editor.History.UndoCommand.CanExecute(null));
        });
    }

    private static DataGridRow RowAt(DataGrid grid, int index)
        => (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(index);

    private static SpriteRowViewModel[]? DragRows(SpriteSequenceEditorWindow view)
        => (SpriteRowViewModel[]?)typeof(SpriteSequenceEditorWindow).GetField("_dragRows", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view);

    private static void Press(DependencyObject source, RoutedEvent routed)
        => ((UIElement)source).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routed });

    // Drops a row at a height of another row, from 0 at its top to 1 at its bottom.
    private static void Drop(DataGrid grid, int index, double height, SpriteRowViewModel dragged)
    {
        DataGridRow row = RowAt(grid, index);
        ConstructorInfo constructor = typeof(DragEventArgs).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
        var data = new DataObject(nameof(SpriteRowViewModel), new[] { dragged });
        var e = (DragEventArgs)constructor.Invoke([data, DragDropKeyStates.LeftMouseButton, DragDropEffects.Move, row, new Point(4.0, row.ActualHeight * height)]);

        e.RoutedEvent = DragDrop.DropEvent;
        row.RaiseEvent(e);
        InputWindow.Flush();
    }

    private static void Run(Action<SpriteSequenceEditorWindow, DataGrid, SpriteSequenceEditorWindowViewModel> body)
        => Run((view, grid, editor, _) => body(view, grid, editor));

    private static void Run(Action<SpriteSequenceEditorWindow, DataGrid, SpriteSequenceEditorWindowViewModel, InputWindow> body)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();
            WadSpriteSequence sequence = host.Wads.Destination.SpriteSequences.Values.First();

            while (sequence.Sprites.Count < 60)
                sequence.Sprites.Add(new WadSprite { Texture = sequence.Sprites[0].Texture });

            var editor = new SpriteSequenceEditorWindowViewModel(host.OpenEditor(sequence.Id), sequence, new LocalizationService());

            var view = new SpriteSequenceEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 800.0, 500.0);

            body(view, (DataGrid)view.FindName("spritesGrid"), editor, window);
        });
    }
}
