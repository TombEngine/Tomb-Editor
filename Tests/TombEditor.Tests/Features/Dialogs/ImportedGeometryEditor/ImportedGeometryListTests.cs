using System.Windows.Controls;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.ImportedGeometryEditor;

/// <summary>The list of the models in the window of an imported geometry object.</summary>
[TestClass]
[DoNotParallelize]
public class ImportedGeometryListTests
{
    [TestMethod]
    public void TheNameCanBeEdited_AndGoesToTheLevelAsOneUndoStep()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var settings = rig.Editor.Level.Settings;
            var geometry = new ImportedGeometry();

            settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Before", Path = "missing.obj" });
            settings.ImportedGeometries.Add(geometry);

            var viewModel = new ImportedGeometryWindowViewModel(new ImportedGeometryInstance { Model = geometry }, settings, editor: rig.Editor);
            var view = new ImportedGeometryWindow();

            using (new ShownView(view, viewModel))
            {
                DataGrid grid = ShownView.Find<DataGrid>(view).Single();

                grid.CurrentCell = new DataGridCellInfo(viewModel.Geometries.Single(row => row.Object.UniqueID == geometry.UniqueID), grid.Columns[0]);

                Assert.IsTrue(grid.BeginEdit(), "The name is no read-only column.");
                ShownView.Pump();

                ShownView.Find<TextBox>(grid).Single().Text = "After";

                Assert.IsTrue(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
                Assert.AreEqual("After", viewModel.NewLevelSettings.ImportedGeometryFromID(geometry.UniqueID).Info.Name);
            }

            Assert.AreEqual("Before", settings.ImportedGeometryFromID(geometry.UniqueID).Info.Name, "The level changes with OK only.");

            rig.Editor.UpdateLevelSettingsWithUndo(viewModel.NewLevelSettings);

            Assert.AreEqual("After", rig.Editor.Level.Settings.ImportedGeometryFromID(geometry.UniqueID).Info.Name);

            rig.Editor.UndoManager.Undo();

            Assert.AreEqual("Before", rig.Editor.Level.Settings.ImportedGeometryFromID(geometry.UniqueID).Info.Name);
            Assert.IsFalse(rig.Editor.UndoManager.UndoPossible);

            viewModel.Dispose();
        });

    [TestMethod]
    public void DeleteTakesEverySelectedModel()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var settings = rig.Editor.Level.Settings;

            Mock.Get(scope.Messages).SetReturnsDefault(true);
            settings.ImportedGeometries.Clear();

            for (int index = 0; index < 3; index++)
            {
                var geometry = new ImportedGeometry();

                settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model " + index, Path = "missing.obj" });
                settings.ImportedGeometries.Add(geometry);
            }

            var viewModel = new ImportedGeometryWindowViewModel(new ImportedGeometryInstance(), settings, editor: rig.Editor);
            var view = new ImportedGeometryWindow();

            using (new ShownView(view, viewModel))
            {
                DataGrid grid = ShownView.Find<DataGrid>(view).Single();

                _ = grid.SelectedItems.Add(viewModel.Geometries[0]);
                _ = grid.SelectedItems.Add(viewModel.Geometries[2]);
                ShownView.Pump();
                viewModel.DeleteImportedGeometryCommand.Execute(null);

                Assert.AreEqual("Model 1", viewModel.Geometries.Single().Name);
                Assert.AreEqual(1, viewModel.NewLevelSettings.ImportedGeometries.Count);
            }

            viewModel.Dispose();
        });

    [TestMethod]
    public void ARowThatIsSelectedByTheWindow_ComesIntoView()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var settings = rig.Editor.Level.Settings;

            for (int index = 0; index < 200; index++)
            {
                var geometry = new ImportedGeometry();

                settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model " + index, Path = "missing.obj" });
                settings.ImportedGeometries.Add(geometry);
            }

            var viewModel = new ImportedGeometryWindowViewModel(new ImportedGeometryInstance(), settings, editor: rig.Editor);
            var view = new ImportedGeometryWindow();

            using (new ShownView(view, viewModel))
            {
                DataGrid grid = ShownView.Find<DataGrid>(view).Single();

                Assert.IsNull(grid.ItemContainerGenerator.ContainerFromItem(viewModel.Geometries[^1]), "The last row is below the shown ones.");

                viewModel.SelectedGeometry = viewModel.Geometries[^1];
                ShownView.Pump();

                Assert.IsNotNull(grid.ItemContainerGenerator.ContainerFromItem(viewModel.Geometries[^1]));
            }

            viewModel.Dispose();
        });
}
