using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Objects;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.Dialogs.Search;

/// <summary>The keys and the selection in the results of the search window.</summary>
[TestClass]
[DoNotParallelize]
public class SearchWindowTests
{
    [TestMethod]
    public void DeleteOnAResult_DeletesTheObject()
        => Run((rig, viewModel, grid) =>
        {
            SearchWindowViewModel.SearchResultRow row = RowOf(viewModel, rig.Handles.Light);

            grid.SelectedItem = row;
            grid.ScrollIntoView(row);
            ShownView.Pump();

            DataGridCell cell = ShownView.Find<DataGridCell>(grid.ItemContainerGenerator.ContainerFromItem(row)).First();

            ShownView.Focus(cell);
            _ = ShownView.Press(cell, Key.Delete);
            SurfaceRig.Pump();

            Assert.IsNull(rig.Handles.Light.Room, "The object is gone from its room.");
        });

    [TestMethod]
    public void ASecondResultInTheSelection_IsShownInTheEditor()
        => Run((rig, viewModel, grid) =>
        {
            grid.SelectedItem = RowOf(viewModel, rig.Handles.Camera);
            ShownView.Pump();

            Assert.AreSame(rig.Handles.Camera, rig.Workspace.Selection.Object);

            _ = grid.SelectedItems.Add(RowOf(viewModel, rig.Handles.Sink));
            ShownView.Pump();

            Assert.AreEqual(2, grid.SelectedItems.Count);
            Assert.AreSame(rig.Handles.Sink, rig.Workspace.Selection.Object);
        });

    [TestMethod]
    public void AnObjectThatIsDeletedElsewhereLeavesTheResults_AndNoOtherResultIsShownInstead()
        => Run((rig, viewModel, grid) =>
        {
            grid.SelectedItem = RowOf(viewModel, rig.Handles.Light);
            ShownView.Pump();

            Assert.AreSame(rig.Handles.Light, rig.Workspace.Selection.Object);

            rig.Workspace.Get<ObjectDeletion>().Delete([rig.Handles.Light]);
            SurfaceRig.Pump();

            Assert.IsFalse(viewModel.Rows.Any(row => ReferenceEquals(row.Target, rig.Handles.Light)));
            Assert.IsNull(viewModel.SelectedRow);
            Assert.IsNull(rig.Workspace.Selection.Object, "The selection of the editor is empty, and the results do not fill it again.");

            SearchWindowViewModel.SearchResultRow selected = RowOf(viewModel, rig.Handles.Camera);

            grid.SelectedItem = selected;
            ShownView.Pump();
            rig.Workspace.Get<ObjectDeletion>().Delete([rig.Handles.Sink]);
            SurfaceRig.Pump();

            Assert.IsFalse(viewModel.Rows.Any(row => ReferenceEquals(row.Target, rig.Handles.Sink)));
            Assert.AreSame(selected, grid.SelectedItem);
            Assert.AreSame(rig.Handles.Camera, rig.Workspace.Selection.Object);
        });

    private static SearchWindowViewModel.SearchResultRow RowOf(SearchWindowViewModel viewModel, ObjectInstance target)
        => viewModel.Rows.First(row => ReferenceEquals(row.Target, target));

    private static void Run(Action<SurfaceRig, SearchWindowViewModel, DataGrid> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var messages = Mock.Get(rig.Provider.GetRequiredService<IMessageService>());

            messages.SetReturnsDefault(true);

            var viewModel = rig.Workspace.MakeTool<SearchWindowViewModel>();

            viewModel.Scope = SearchWindowViewModel.ScopeMode.AllObjects;
            var view = new SearchWindow();

            using (new ShownView(view, viewModel))
                body(rig, viewModel, ShownView.Find<DataGrid>(view).Single());

            viewModel.Dispose();
        });
}
