using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.Extensions;
using TestSupport;
using TombEditor.Features.LevelProblems;
using TombEditor.LevelProblems;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.ViewModels;
using TombLib.WPF.Views;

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

        // Until the button is released, the grid selects all rows from the first one to the next that is pressed.
        grid.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseUpEvent });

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

    [TestMethod]
    public void TheMenuIgnoresTheRowUnderTheMouse_AndTheNoteStandsBelowIt() => WithView(3, static (workspace, panel, view) =>
    {
        DataGrid grid = view.ProblemsGrid;
        LevelFinding finding = panel.Rows[2].Finding!;
        panel.SelectedRow = panel.Rows[0];
        ShownView.Pump();

        RightClick(Texts(grid, panel.Rows[2])[0]);
        Assert.AreSame(panel.Rows[2], panel.SelectedRow);
        CollectionAssert.AreEqual(new[] { "Ignore in this level...", "Ignore in this room..." }, OpenMenu(grid));

        using (var cancelled = new InputBoxAnswer(null))
        {
            panel.IgnoreInRoomCommand.Execute(null);
            Assert.IsTrue(cancelled.WasAsked);
            Assert.AreEqual(0, panel.IgnoredCount);
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }

        using (new InputBoxAnswer("on purpose"))
            panel.IgnoreInRoomCommand.Execute(null);

        ShownView.Pump();
        Assert.AreEqual(1, panel.IgnoredCount);
        Assert.AreEqual(2, grid.Items.Count);
        Assert.AreEqual("on purpose", finding.Room!.IgnoredFindings[finding.Id!]);
        Assert.IsTrue(grid.IsKeyboardFocusWithin, "The keyboard goes on with the next row.");

        panel.ShowIgnored = true;
        ShownView.Pump();
        LevelProblemRow row = panel.Rows.Single(static row => row.IsIgnored);
        TextBlock[] texts = Texts(grid, row);
        CollectionAssert.AreEqual(new[] { row.Message, "on purpose" }, texts.Where(static text => text.IsVisible).Select(static text => text.Text).ToArray());
        Assert.AreEqual(texts[1].Foreground.ToString(), texts[0].Foreground.ToString(), "The message is as quiet as the note.");
        Assert.AreNotEqual(texts[0].Foreground.ToString(), Texts(grid, panel.Rows[0])[0].Foreground.ToString());
        StringAssert.StartsWith((string)texts[0].ToolTip, finding.Id);

        RightClick(texts[0]);
        CollectionAssert.AreEqual(new[] { "Edit note...", "Stop ignoring" }, OpenMenu(grid));

        string? shown = null;
        using (new DialogAnswer<InputBoxWindowViewModel>(box =>
        {
            shown = box.Value;
            box.Value = string.Empty;
            box.ConfirmCommand.Execute(null);
        }))
        {
            panel.EditNoteCommand.Execute(null);
        }

        Assert.AreEqual("on purpose", shown);
        Assert.AreEqual(string.Empty, finding.Room.IgnoredFindings[finding.Id!]);
    }, withIds: true);

    [TestMethod]
    public void OneBoxIgnoresAllSelectedRows_AndARightClickOnOneOfThemKeepsThem() => WithView(3, static (workspace, panel, view) =>
    {
        DataGrid grid = view.ProblemsGrid;
        grid.SelectAll();
        ShownView.Pump();
        RightClick(Texts(grid, panel.Rows[2])[0]);
        Assert.AreEqual(3, grid.SelectedItems.Count);

        using (new InputBoxAnswer("both"))
            panel.IgnoreInLevelCommand.Execute(null);

        ShownView.Pump();
        CollectionAssert.AreEqual(new[] { "Few.One=both", "Few.Two=both" }, workspace.Level.Settings.IgnoredFindings.Select(static entry => entry.Key + "=" + entry.Value).ToArray());
        workspace.Undo.Undo();
        Assert.IsTrue(workspace.Level.Settings.IgnoredFindings.IsEmpty);
    }, withIds: true);

    [TestMethod]
    public void TheBoxOfTheNoteTakesOneLineUpToItsLimit() => StaUiThread.Run(static () =>
    {
        using var services = new DialogServiceScope(withWindows: true);
        const int Limit = 30;
        (string Text, string Length) pasted = default;
        bool isFocused = false;

        using var answer = new DialogAnswer<InputBoxWindowViewModel>(box =>
        {
            ShownView.Pump();
            Window window = Application.Current.Windows.OfType<Window>().Single(static window => ShownView.Find<InputBoxWindow>(window).Any());
            TextBox field = ShownView.Find<TextBox>(window).Single();
            isFocused = FocusManager.GetFocusedElement(window) == field;
            Clipboard.SetText("a platform\r\nmoves here abcdef \U0001F600\U0001F600");
            field.Paste();
            pasted = (box.Value, box.LengthText);
            box.ConfirmCommand.Execute(null);
        });

        string? result = InputBox.Show(null, "Title", "Label", allowEmpty: true, maxLength: Limit);

        Assert.IsTrue(isFocused);
        Assert.AreEqual(("a platform moves here abcdef", "28 / 30"), pasted);
        Assert.AreEqual(pasted.Text, result);
    });

    private static void RightClick(UIElement target)
    {
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseDownEvent });
        ShownView.Pump();
    }

    // The visible texts of the menu of the list.
    private static string[] OpenMenu(DataGrid grid)
    {
        ContextMenu menu = grid.ContextMenu!;
        menu.PlacementTarget = grid;
        menu.IsOpen = true;
        ShownView.Pump();
        string[] texts = [.. menu.Items.OfType<MenuItem>().Where(static item => item.IsVisible && item.IsEnabled).Select(static item => (string)item.Header)];
        menu.IsOpen = false;
        ShownView.Pump();

        return texts;
    }

    [TestMethod]
    public void TheLineOfTheRunningCheckMovesByItself_AndItsStopHandsTheKeyboardToTheNextCheck() => WithList(3, static (list, workspace, panel, view) =>
    {
        Assert.IsFalse(view.StopButton.IsVisible || view.StatusLine.IsVisible);

        list.Running = new LevelCheckState(list.Checks[0], 1, 2, null, TimeSpan.Zero);
        list.Announce();
        ShownView.Pump();

        Assert.IsTrue(view.StopButton.IsVisible && view.StatusLine.IsVisible);
        Assert.IsTrue(view.ProblemsGrid.IsEnabled, "The list can be used meanwhile.");
        Point place = view.StopButton.TranslatePoint(default, view);

        list.Running = list.Running with { Progress = "1,234,567 places looked at" };
        UiPump.WaitUntil(() => view.StatusLine.Text.Contains("1,234,567", StringComparison.Ordinal), "the number of the check");
        Assert.AreEqual(place, view.StopButton.TranslatePoint(default, view));

        ShownView.Focus(view.StopButton);
        view.StopButton.Command.Execute(null);
        Assert.AreEqual(1, list.Stops);

        list.Running = null;
        list.LastEnd = LevelCheckEnd.Stopped;
        list.Announce();
        ShownView.Pump();

        Assert.IsFalse(view.StopButton.IsVisible);
        Assert.AreSame(view.CheckButton, Keyboard.FocusedElement);
    });

    [TestMethod]
    public void AtItsSmallestSize_TheLineOfTheCheckLeavesRoomForTheList() => StaUiThread.Run(static () =>
    {
        using var services = new DialogServiceScope(withWindows: true);
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TR4));
        var list = new StubProblems(workspace, [StubProblems.Finding("few", LevelFindingSeverity.Warning)]);
        var view = new LevelProblemsView();
        view.Attach(workspace.MakePanel<LevelProblemsViewModel>(list));
        list.Running = new LevelCheckState(list.Checks[0], 18, 19, "34,000 places looked at", TimeSpan.FromSeconds(42.0));
        list.Announce();

        LayoutFit.Lay(view, view.MinWidth, view.MinHeight);

        Rect button = view.StopButton.TransformToAncestor(view).TransformBounds(new Rect(view.StopButton.RenderSize));
        Rect line = view.StatusLine.TransformToAncestor(view).TransformBounds(new Rect(view.StatusLine.RenderSize));
        Rect grid = view.ProblemsGrid.TransformToAncestor(view).TransformBounds(new Rect(view.ProblemsGrid.RenderSize));
        string places = $"{button} {line} {grid} {view.ProblemsGrid.ColumnHeaderHeight}";

        Assert.IsTrue(view.StopButton.ActualHeight >= view.StopButton.DesiredSize.Height && line.Bottom <= grid.Top && line.Right <= view.MinWidth, places);
        Assert.IsTrue(grid.Height >= 44.0 && grid.Bottom <= view.MinHeight, "The header and a row: " + places);

        view.Cleanup();
    });

    // A screen reader speaks the note only when it is told of the change, which needs one that listens; the rest is seen here.
    [TestMethod]
    public void TheNoteIsALiveText() => WithList(1, static (list, _, panel, view) =>
    {
        list.LastEnd = LevelCheckEnd.Changed;
        list.Announce();
        ShownView.Pump();

        TextBlock note = ShownView.Find<TextBlock>(view).Single(text => text.Text == panel.AgeNote);

        Assert.IsTrue(note.IsVisible && note.Text.Length > 0);
        Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(note));
        Assert.AreEqual(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(view.StatusLine));

        list.LastEnd = LevelCheckEnd.Done;
        list.Announce();
        Assert.AreEqual(string.Empty, note.Text);
    });

    private static DataGridCell Cell(DataGrid grid, LevelProblemRow row)
        => grid.Columns[1].GetCellContent(row).FindVisualAncestorOrSelf<DataGridCell>()!;

    private static TextBlock[] Texts(DataGrid grid, LevelProblemRow row)
        => [.. ShownView.Find<TextBlock>(grid.Columns[1].GetCellContent(row))];

    private static ToggleButton Arrow(DataGrid grid, LevelProblemRow row)
        => ShownView.Find<ToggleButton>(grid.Columns[0].GetCellContent(row)).Single();

    // A problem with several places and one with a single place.
    private static void WithView(int places, Action<Workspace, LevelProblemsViewModel, LevelProblemsView> body, bool withIds = false)
        => WithList(places, (_, workspace, panel, view) => body(workspace, panel, view), withIds);

    private static void WithList(int places, Action<StubProblems, Workspace, LevelProblemsViewModel, LevelProblemsView> body, bool withIds = false) => StaUiThread.Run(() =>
    {
        using var services = new DialogServiceScope(withWindows: true);
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TR4));
        Room room = workspace.Room;
        var list = new StubProblems(workspace,
        [
            StubProblems.AtPlaces("few", room, [.. Enumerable.Range(0, places).Select(static index => (2 + index % 3, 1 + index / 3))]),
            StubProblems.Finding("few", LevelFindingSeverity.Warning) with { Room = room, Sector = new VectorInt2(5, 5) }
        ]);

        if (withIds)
        {
            // Two problems of the room and one of the level, which has the message of the first.
            list.Findings = [StubProblems.WithId("few", "Few.One", room), StubProblems.WithId("few", "Few.One"), StubProblems.WithId("few", "Few.Two", room)];
        }

        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        var view = new LevelProblemsView();
        view.Attach(panel);
        list.Announce();

        using (new ShownView(view))
            body(list, workspace, panel, view);

        view.Cleanup();
    });
}
