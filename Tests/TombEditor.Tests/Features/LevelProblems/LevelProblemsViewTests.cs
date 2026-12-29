using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TestSupport;
using TombEditor.Features.LevelProblems;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Tests.Features.LevelProblems;

/// <summary>The rows of the level problems in their grid: the arrow of a problem with several places, the keys, the order of the columns, and the speed with very many places.</summary>
[TestClass]
[DoNotParallelize]
public class LevelProblemsViewTests
{
    [TestMethod]
    public void TheArrowExpandsItsRow_AndADoubleClickOnItGoesNowhere() => WithView(3, static (workspace, panel, view) =>
    {
        DataGrid grid = view.ProblemsGrid;
        ToggleButton arrow = Arrow(grid, panel.Rows[0]);
        int jumps = 0;

        Assert.IsTrue(arrow.IsVisible);
        Assert.IsTrue(AutomationProperties.GetName(arrow).Length > 0);
        Assert.IsFalse(Arrow(grid, panel.Rows[1]).IsVisible, "A problem at one place has no arrow.");

        arrow.Command.Execute(arrow.CommandParameter);
        ShownView.Pump();

        Assert.IsTrue(arrow.IsChecked == true && panel.Rows[0].IsExpanded);
        Assert.AreEqual(5, grid.Items.Count);
        Assert.IsFalse(Arrow(grid, panel.Rows[1]).IsVisible);

        RowDoubleClick.SetCommand(grid, new CommunityToolkit.Mvvm.Input.RelayCommand(() => jumps++));
        ShownView.Click(arrow, clicks: 2);
        Assert.AreEqual(0, jumps);

        ShownView.Click((UIElement)grid.Columns[1].GetCellContent(panel.Rows[2]), clicks: 2);
        Assert.AreEqual(1, jumps);
        Assert.AreSame(panel.Rows[2], panel.SelectedRow);
    });

    [TestMethod]
    public void TheKeysExpandAndCollapse_AndTheFocusFollows_AndEnterGoesToThePlace() => WithView(3, static (workspace, panel, view) =>
    {
        LevelProblemRow parent = panel.Rows[0];
        panel.SelectedRow = parent;
        ShownView.Pump();
        ShownView.Focus(Cell(view.ProblemsGrid, parent));

        Press(Key.Right);
        Assert.IsTrue(parent.IsExpanded);
        AssertFocused(parent);

        Press(Key.Right);
        AssertFocused(panel.Rows[1]);

        Press(Key.Down);
        AssertFocused(panel.Rows[2]);

        Press(Key.Enter);
        Assert.AreEqual(panel.Rows[2].Place!.Sector, workspace.Selection.Sectors.Start);

        Press(Key.Left);
        AssertFocused(parent);

        Press(Key.Left);
        Assert.IsFalse(parent.IsExpanded);
        AssertFocused(parent);

        static void Press(Key key) => Assert.IsTrue(ShownView.Press((UIElement)Keyboard.FocusedElement, key), key.ToString());

        void AssertFocused(LevelProblemRow row)
        {
            Assert.AreSame(row, panel.SelectedRow);
            Assert.AreSame(row, ((FrameworkElement)Keyboard.FocusedElement).DataContext);
        }
    });

    [TestMethod]
    public void TheSelectedRowShowsItsWholeText_AndTheAdviceOnceBelowIt() => WithView(3, static (workspace, panel, view) =>
    {
        LevelProblemRow row = panel.Rows[0];
        TextBlock[] closed = Texts(view.ProblemsGrid, row);

        Assert.AreEqual(row.Message, closed.Single(static text => text.IsVisible).Text);
        Assert.AreEqual(TextWrapping.NoWrap, closed[0].TextWrapping);

        panel.SelectedRow = row;
        ShownView.Pump();
        TextBlock[] open = Texts(view.ProblemsGrid, row);

        CollectionAssert.AreEqual(new[] { row.Message, row.Suggestion }, open.Where(static text => text.IsVisible).Select(static text => text.Text).ToArray());
        Assert.AreEqual(TextWrapping.Wrap, open[0].TextWrapping);

        // Without the mouse, the row before closes at once.
        panel.SelectedRow = panel.Rows[1];
        ShownView.Pump();
        Assert.IsFalse(row.IsOpen);
        Assert.IsTrue(panel.Rows[1].IsOpen);

        panel.ToggleExpansionCommand.Execute(row);
        panel.SelectedRow = panel.Rows[1];
        ShownView.Pump();
        Assert.AreEqual(panel.Rows[1].Message, Texts(view.ProblemsGrid, panel.Rows[1]).Single(static text => text.IsVisible).Text, "A place has no advice.");
    });

    [TestMethod]
    public void AClickedRowStaysUnderTheMouse_UntilNoDoubleClickCanFollow() => WithView(3, static (workspace, panel, view) =>
    {
        DataGrid grid = view.ProblemsGrid;
        (LevelProblemRow above, LevelProblemRow clicked) = (panel.Rows[0], panel.Rows[1]);
        double top = Top(clicked);

        panel.SelectedRow = above;
        ShownView.Pump();
        double pushedDown = Top(clicked);
        Assert.IsTrue(pushedDown > top);

        ShownView.Click(Texts(grid, clicked)[0]);
        Assert.AreSame(clicked, panel.SelectedRow);
        Assert.IsTrue(clicked.IsOpen);
        Assert.AreEqual(pushedDown, Top(clicked), "The row above stays open.");

        var watch = Stopwatch.StartNew();

        while (above.IsOpen && watch.Elapsed < TimeSpan.FromSeconds(10))
        {
            Thread.Sleep(20);
            ShownView.Pump();
        }

        Assert.IsFalse(above.IsOpen);
        Assert.AreEqual(top, Top(clicked));

        double Top(LevelProblemRow row) => Texts(grid, row)[0].TranslatePoint(default, grid).Y;
    });

    [TestMethod]
    public void TheHeaderOrdersTheProblems_AndKeepsItsArrowWhenTheRowsChange() => WithView(3, static (workspace, panel, view) =>
    {
        DataGrid grid = view.ProblemsGrid;
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        DataGridColumnHeader header = ShownView.Find<DataGridColumnHeader>(grid).Single(static header => header.Column?.SortMemberPath == nameof(LevelProblemRow.SectorOrder));

        for (int click = 0; click < 2; click++)
            typeof(DataGridColumnHeader).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(header, null);

        ShownView.Pump();

        Assert.IsTrue(panel.IsSortedDescending);
        Assert.AreEqual(System.ComponentModel.ListSortDirection.Descending, header.Column.SortDirection);
        Assert.IsFalse(panel.Rows[0].HasPlaces);

        panel.ShowErrors = false;
        ShownView.Pump();

        Assert.AreEqual(System.ComponentModel.ListSortDirection.Descending, header.Column.SortDirection);
        Assert.IsTrue(grid.Columns.Where(column => column != header.Column).All(static column => column.SortDirection is null));
    });

    [TestMethod]
    public void ThousandsOfPlacesKeepTheListQuick_AndMakeOnlyTheRowsInSight() => WithView(4000, static (workspace, panel, view) =>
    {
        var watch = Stopwatch.StartNew();

        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        ShownView.Pump();
        TimeSpan expanding = watch.Elapsed;

        Assert.AreEqual(4002, view.ProblemsGrid.Items.Count);
        Assert.IsTrue(ShownView.Find<DataGridRow>(view.ProblemsGrid).Count() < 100);

        watch.Restart();
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        ShownView.Pump();

        Console.WriteLine($"expand {expanding.TotalMilliseconds:0} ms, collapse {watch.ElapsedMilliseconds} ms");
        Assert.AreEqual(2, view.ProblemsGrid.Items.Count);
        Assert.IsTrue(expanding + watch.Elapsed < TimeSpan.FromSeconds(5), $"{expanding + watch.Elapsed}");
    });

    private static DataGridCell Cell(DataGrid grid, LevelProblemRow row)
        => grid.Columns[1].GetCellContent(row).FindVisualAncestorOrSelf<DataGridCell>()!;

    private static TextBlock[] Texts(DataGrid grid, LevelProblemRow row)
        => [.. ShownView.Find<TextBlock>(grid.Columns[1].GetCellContent(row))];

    private static ToggleButton Arrow(DataGrid grid, LevelProblemRow row)
        => ShownView.Find<ToggleButton>(grid.Columns[0].GetCellContent(row)).Single();

    // A problem with several places and one with a single place.
    private static void WithView(int places, Action<Workspace, LevelProblemsViewModel, LevelProblemsView> body) => StaUiThread.Run(() =>
    {
        using var services = new DialogServiceScope();
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TR4));
        Room room = workspace.Room;
        var list = new StubProblems(workspace,
        [
            StubProblems.AtPlaces("few", room, [.. Enumerable.Range(0, places).Select(static index => (2 + index % 3, 1 + index / 3))]),
            StubProblems.Finding("few", LevelFindingSeverity.Warning) with { Room = room, Sector = new VectorInt2(5, 5) }
        ]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        var view = new LevelProblemsView();
        view.Attach(panel);
        list.Announce();

        using (new ShownView(view))
            body(workspace, panel, view);

        view.Cleanup();
    });
}
