using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The list of the functions that a right click on a node opens.</summary>
[TestClass]
[DoNotParallelize]
public class FunctionListWindowTests
{
    [TestMethod]
    [DataRow(-5000.0, -5000.0)]
    [DataRow(5000.0, 5000.0)]
    [DataRow(150.0, 120.0)]
    public void TheListOpensAtThePointer_OnItsMonitor(double x, double y)
        => StaUiThread.Run(() =>
        {
            var window = new FunctionListWindow([new NodeFunction { Name = "Open door", Section = "Doors" }], new Point(x, y));

            window.Show();
            ShownView.Pump();

            try
            {
                Point place = window.PointToScreen(default);
                Point end = window.PointToScreen(new Point(window.ActualWidth, window.ActualHeight));

                // Each edge is at the pointer or, when the list would not fit there, at the edge of the screen.
                Assert.AreEqual(Math.Max(0.0, Math.Min(x, SystemParameters.WorkArea.Right - (end.X - place.X))), place.X, 1.0);
                Assert.AreEqual(Math.Max(0.0, Math.Min(y, SystemParameters.WorkArea.Bottom - (end.Y - place.Y))), place.Y, 1.0);
            }
            finally
            {
                window.Close();
                ShownView.Pump();
            }
        });

    [TestMethod]
    public void OnlyADoubleClickOnAFunctionChoosesIt()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            NodeFunction[] functions = [.. Enumerable.Range(0, 60).Select(static index => new NodeFunction { Name = "Function " + index, Section = "Section" })];
            var window = new FunctionListWindow(functions, new Point(20.0, 20.0));

            window.Show();
            ShownView.Pump();

            try
            {
                var tree = (TreeView)window.FindName("functionTree");

                ((TreeViewItem)tree.ItemContainerGenerator.ContainerFromIndex(0)).IsExpanded = true;
                ShownView.Pump();

                TreeViewItem row = ShownView.Find<TreeViewItem>(tree).ElementAt(1);

                row.IsSelected = true;
                ShownView.Pump();

                ScrollBar bar = ShownView.Find<ScrollBar>(tree).First(static bar => bar.Orientation == Orientation.Vertical);

                ShownView.Click(ShownView.Find<RepeatButton>(bar).First(), clicks: 2);
                Assert.IsNull(window.ChosenFunction, "The scroll bar is no function.");
                Assert.IsTrue(window.IsVisible);

                ShownView.Click(row, clicks: 2);
                Assert.AreEqual("Function 0", window.ChosenFunction?.Name);
            }
            finally
            {
                window.Close();
                ShownView.Pump();
            }
        });

    [TestMethod]
    public void TheSearchShowsTheMatches_KeepsTheSelectedFunction_AndDownAndEnterChooseOne()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            NodeFunction[] functions =
            [
                new NodeFunction { Name = "Open door", Section = "Doors", Description = "Opens it." },
                new NodeFunction { Name = "Close door", Section = "Doors", Description = "Closes it." },
                new NodeFunction { Name = "Play sound", Section = "Sounds", Description = "Plays it." }
            ];
            var window = new FunctionListWindow(functions, new Point(20.0, 20.0));

            window.Show();
            _ = window.Activate();
            ShownView.Pump();

            try
            {
                var tree = (TreeView)window.FindName("functionTree");
                var search = (SearchBox)window.FindName("searchBox");
                var description = (TextBlock)window.FindName("descriptionText");

                RowOf(tree, 0).IsExpanded = true;
                ShownView.Pump();
                ShownView.Find<TreeViewItem>(tree).ElementAt(1).IsSelected = true;
                ShownView.Pump();
                Assert.AreEqual("Opens it.", description.Text);

                Search(search, "sound");
                CollectionAssert.AreEqual(new[] { "Sounds", "Play sound" }, TextsOf(tree));
                Assert.IsNull(tree.SelectedItem, "Nothing that the search shows is selected.");
                Assert.AreEqual(string.Empty, description.Text);

                Search(search, string.Empty);
                CollectionAssert.AreEqual(new[] { "Doors", "Open door", "Close door", "Sounds" }, TextsOf(tree), "The section that the search opened is closed again.");
                Assert.IsTrue(ShownView.Find<TreeViewItem>(tree).ElementAt(1).IsSelected);
                Assert.AreEqual("Opens it.", description.Text);

                // Without an exact match the search accepts a wrong letter.
                Search(search, "soumd");
                CollectionAssert.AreEqual(new[] { "Sounds", "Play sound" }, TextsOf(tree));

                ShownView.Focus(search);
                Assert.IsTrue(ShownView.Press(search, Key.Enter));
                Assert.IsNull(tree.SelectedItem);
                Assert.IsTrue(window.IsVisible);

                Assert.IsTrue(ShownView.Press(search, Key.Down));
                Assert.IsTrue(tree.IsKeyboardFocusWithin);
                _ = ShownView.Press((TreeViewItem)Keyboard.FocusedElement, Key.Enter);
                Assert.AreEqual("Play sound", window.ChosenFunction?.Name);
            }
            finally
            {
                window.Close();
                ShownView.Pump();
            }
        });

    [TestMethod]
    public void EscapeClearsTheSearch_AndThenClosesTheList()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            var window = new FunctionListWindow([new NodeFunction { Name = "Open door", Section = "Doors" }], new Point(20.0, 20.0));

            window.Show();
            _ = window.Activate();
            ShownView.Pump();

            var search = (SearchBox)window.FindName("searchBox");

            search.Text = "door";
            _ = ShownView.Press(search, Key.Escape);
            Assert.AreEqual(string.Empty, search.Text);
            Assert.IsTrue(window.IsVisible);

            _ = ShownView.Press(search, Key.Escape);
            Assert.IsFalse(window.IsVisible);
        });

    private static TreeViewItem RowOf(TreeView tree, int index) => (TreeViewItem)tree.ItemContainerGenerator.ContainerFromIndex(index);

    private static void Search(SearchBox box, string text)
    {
        box.Text = text;
        box.ApplySearchText();
        ShownView.Pump();
    }

    // The texts of the rows that the tree shows.
    private static string[] TextsOf(TreeView tree)
        => [.. ShownView.Find<TreeViewItem>(tree).Where(static row => row.IsVisible).Select(static row => ShownView.Find<TextBlock>(row).First(static text => text.Text.Length > 1).Text)];
}
