using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.Wad;

namespace TombEditor.Tests.Features.Dialogs.ReplaceObject;

/// <summary>Dropping an item on the window that replaces objects.</summary>
[TestClass]
[DoNotParallelize]
public class ReplaceObjectWindowTests
{
    [TestMethod]
    public void AnItemCanBeDroppedOnTheBoxes()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var viewModel = rig.Workspace.MakeTool<ReplaceObjectWindowViewModel>();
            var view = new ReplaceObjectWindow();
            var item = new WadMoveable(new WadMoveableId(rig.Handles.Door.WadObjectId.TypeId));

            using (new ShownView(view, viewModel, 620.0, 300.0))
            {
                var source = (TextBox)view.FindName("tbSource");
                string before = viewModel.SourceText;

                Assert.AreEqual(DragDropEffects.Copy, ShownView.Drag(source, DragDrop.DragEnterEvent, item));
                Assert.AreEqual(DragDropEffects.Copy, ShownView.Drag(source, DragDrop.DragOverEvent, item));

                _ = ShownView.Drag(source, DragDrop.DropEvent, item);

                Assert.AreNotEqual(before, viewModel.SourceText);
            }
        });

    [TestMethod]
    public void ASwapWithOneObject_AsksForTheOtherOne_AndNamesTheValuesOfTheNewSource()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            using var viewModel = rig.Workspace.MakeTool<ReplaceObjectWindowViewModel>();
            string prompt = viewModel.SourceText;

            viewModel.ToggleItem(rig.Handles.Door, ReplaceObjectWindowViewModel.ObjectSelectionType.Source);

            string door = viewModel.SourceText;
            string[] choices = [.. viewModel.SearchTypes];

            viewModel.SwapSourceDestCommand.Execute(null);

            Assert.AreEqual(door, viewModel.DestText);
            Assert.AreEqual(prompt, viewModel.SourceText);
            Assert.AreNotEqual(door, prompt);

            viewModel.SwapSourceDestCommand.Execute(null);

            Assert.AreEqual(door, viewModel.SourceText);
            Assert.AreEqual(string.Empty, viewModel.DestText);
            CollectionAssert.AreEqual(choices, viewModel.SearchTypes);
        });
}
