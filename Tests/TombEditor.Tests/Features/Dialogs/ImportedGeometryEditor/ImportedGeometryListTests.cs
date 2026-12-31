using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Nickelony.Toolkit.Dialogs;
using TestSupport;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.LevelResources;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;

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
            var settings = rig.Workspace.Level.Settings;
            var geometry = new ImportedGeometry();

            settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Before", Path = "missing.obj" });
            settings.ImportedGeometries.Add(geometry);

            var viewModel = rig.Workspace.MakeWindow<ImportedGeometryWindowViewModel>(new ImportedGeometryInstance { Model = geometry }, settings);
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

            rig.Workspace.Undo.UpdateLevelSettingsWithUndo(viewModel.NewLevelSettings);

            Assert.AreEqual("After", rig.Workspace.Level.Settings.ImportedGeometryFromID(geometry.UniqueID).Info.Name);

            rig.Workspace.Undo.Undo();

            Assert.AreEqual("Before", rig.Workspace.Level.Settings.ImportedGeometryFromID(geometry.UniqueID).Info.Name);
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);

            viewModel.Dispose();
        });

    [TestMethod]
    [DataRow(0, DisplayName = "Name")]
    [DataRow(2, DisplayName = "Path")]
    [DataRow(-1, DisplayName = "Status")]
    public void ADoubleClickAssignsTheModel_AndEditsNothing(int column)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var settings = rig.Workspace.Level.Settings;

            settings.ImportedGeometries.Clear();

            for (int index = 0; index < 3; index++)
            {
                var geometry = new ImportedGeometry();

                settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model " + index, Path = "missing.obj" });
                settings.ImportedGeometries.Add(geometry);
            }

            var viewModel = rig.Workspace.MakeWindow<ImportedGeometryWindowViewModel>(new ImportedGeometryInstance(), settings);
            var view = new ImportedGeometryWindow();

            using (new ShownView(view, viewModel))
            {
                DataGrid grid = ShownView.Find<DataGrid>(view).Single();
                DataGridColumn clicked = column < 0 ? grid.Columns[^1] : grid.Columns[column];
                DataGridCell cell = ShownView.Find<DataGridCell>(grid).First(cell => cell.Column == clicked && ReferenceEquals(cell.DataContext, viewModel.Geometries[1]));
                var point = new Point(12.0, cell.ActualHeight / 2.0);
                string before = viewModel.AssignedModelDisplay;

                int time = Environment.TickCount;

                WindowMouse.Click(cell, point, time: time);
                ShownView.Pump();
                Assert.AreEqual(before, viewModel.AssignedModelDisplay, "One click only selects.");

                WindowMouse.Click(cell, point, time: time);
                ShownView.Pump();
                StringAssert.Contains(viewModel.AssignedModelDisplay, "Model 1");
                Assert.IsFalse(cell.IsEditing);
            }

            viewModel.Dispose();
        });

    [TestMethod]
    public void DeleteTakesEverySelectedModel()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var settings = rig.Workspace.Level.Settings;

            Mock.Get(rig.Provider.GetRequiredService<IMessageService>()).SetReturnsDefault(true);
            settings.ImportedGeometries.Clear();

            for (int index = 0; index < 3; index++)
            {
                var geometry = new ImportedGeometry();

                settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model " + index, Path = "missing.obj" });
                settings.ImportedGeometries.Add(geometry);
            }

            var viewModel = rig.Workspace.MakeWindow<ImportedGeometryWindowViewModel>(new ImportedGeometryInstance(), settings);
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
            var settings = rig.Workspace.Level.Settings;

            for (int index = 0; index < 200; index++)
            {
                var geometry = new ImportedGeometry();

                settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model " + index, Path = "missing.obj" });
                settings.ImportedGeometries.Add(geometry);
            }

            var viewModel = rig.Workspace.MakeWindow<ImportedGeometryWindowViewModel>(new ImportedGeometryInstance(), settings);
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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OnlyYesRemovesTheModel(bool yes)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var settings = rig.Workspace.Level.Settings.Clone();
            var geometry = new ImportedGeometry();

            settings.ImportedGeometries.Clear();
            settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Name = "Model", Path = "missing.obj" });
            settings.ImportedGeometries.Add(geometry);

            ObservableCollection<ImportedGeometryRow> rows = [new ImportedGeometryRow(settings, geometry, rig.Workspace.Get<ResourceReplacement>())];
            var messages = new AnsweringMessageService(yes);

            new ImportedGeometryListEditor(settings, rows, rig.Workspace.Settings, rig.Workspace.Get<ResourceReplacement>(), new Mock<IDialogService>().Object, messages).Delete(rows.ToList());

            Assert.AreEqual(1, messages.Questions);
            Assert.AreEqual(yes ? 0 : 1, rows.Count);
            Assert.AreEqual(yes ? 0 : 1, settings.ImportedGeometries.Count);
        });

    // Answers as the message box does: each method gives the value that belongs to the button.
    private sealed class AnsweringMessageService(bool yes) : IMessageService
    {
        public int Questions { get; private set; }

        public void ShowInformation(string message, string caption = "Information")
            => Assert.Fail(message);

        public void ShowError(string message, string caption = "Error")
            => Assert.Fail(message);

        public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
            => Answer(true, false);

        public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false)
            where T : struct
            => Answer(yesValue, noValue);

        private T Answer<T>(T yesValue, T noValue)
        {
            Questions++;
            return yes ? yesValue : noValue;
        }
    }
}
