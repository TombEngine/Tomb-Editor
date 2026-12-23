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
using WadTool.Sessions;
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
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();
            WadSpriteSequence sequence = host.Wads.Destination.SpriteSequences.Values.First();
            var editor = new SpriteSequenceEditorWindowViewModel((WadObjectTarget)host.OpenEditor(sequence.Id).Target, sequence, new LocalizationService());

            while (editor.Sprites.Count < 60)
                editor.Sprites.Add(new SpriteRowViewModel(new WadSprite { Texture = sequence.Sprites[0].Texture }, editor.Sprites.Count, static _ => null!));

            var view = new SpriteSequenceEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 800.0, 500.0);

            body(view, (DataGrid)view.FindName("spritesGrid"), editor);
        });
    }
}
