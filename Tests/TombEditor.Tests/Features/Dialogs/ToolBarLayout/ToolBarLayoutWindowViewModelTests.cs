using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.Dialogs.ToolBarLayout;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;

namespace TombEditor.Tests.Features.Dialogs.ToolBarLayout;

/// <summary>Every separator of the toolbar is a row of its own: the buttons act on the row that the user picked, not on the first separator.</summary>
[TestClass]
[DoNotParallelize]
public class ToolBarLayoutWindowViewModelTests
{
    private static readonly string[] s_buttons = ["AddItem", "|", "Undo", "|", "Redo", "|", "SaveLevel"];

    [TestMethod]
    public void RemoveTakesThePickedSeparator()
        => Run((viewModel, tokens) =>
        {
            viewModel.RemoveCommand.Execute(null);

            Assert.AreEqual("AddItem | Undo Redo | SaveLevel", tokens());
        });

    [TestMethod]
    public void MoveTakesThePickedSeparator()
        => Run((viewModel, tokens) =>
        {
            viewModel.MoveDownCommand.Execute(null);

            Assert.AreEqual("AddItem | Undo Redo | | SaveLevel", tokens());
        });

    [TestMethod]
    public void AddPutsAButtonBeforeThePickedSeparator()
        => Run((viewModel, tokens) =>
        {
            viewModel.SelectedAvailable = viewModel.Available[0];
            viewModel.AddCommand.Execute(null);

            Assert.AreEqual("AddItem | Undo | | Redo | SaveLevel", tokens());
        });

    [TestMethod]
    public void EverySeparatorThatIsAddedIsARowOfItsOwn()
        => Run((viewModel, tokens) =>
        {
            viewModel.SelectedAvailable = viewModel.Available.First(static entry => entry.IsSeparator);
            viewModel.AddCommand.Execute(null);
            viewModel.AddCommand.Execute(null);

            Assert.AreEqual(viewModel.Current.Count, viewModel.Current.Distinct(ReferenceEqualityComparer.Instance).Count());
            Assert.IsFalse(viewModel.Current.Contains(viewModel.SelectedAvailable), "The one that can be added stays apart.");

            viewModel.SelectedCurrent = viewModel.Current[4];
            viewModel.MoveDownCommand.Execute(null);
            viewModel.MoveDownCommand.Execute(null);

            Assert.AreEqual("AddItem | Undo | | Redo | | SaveLevel", tokens());
        });

    // The second separator is picked in the shown list.
    private static void Run(Action<ToolBarLayoutWindowViewModel, Func<string>> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();

            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.ToolbarButtons, s_buttons).Result;

            var viewModel = rig.Workspace.MakeWindow<ToolBarLayoutWindowViewModel>(s_buttons.Where(static token => token != "|").Select(static token => new ToolBarLayoutEntry(token)));
            var view = new ToolBarLayoutWindow();

            using (new ShownView(view, viewModel, 560.0, 460.0))
            {
                ListBox list = ShownView.Find<ListBox>(view).Last();

                ((ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(3)).IsSelected = true;
                ShownView.Pump();

                Assert.AreEqual(3, list.SelectedIndex);

                body(viewModel, () =>
                {
                    viewModel.ApplyCommand.Execute(null);

                    return string.Join(' ', rig.Workspace.Settings.Get(UiStateSettings.ToolbarButtons));
                });
            }
        });
}
