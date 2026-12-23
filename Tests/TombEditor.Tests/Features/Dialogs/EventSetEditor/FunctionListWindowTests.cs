using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
}
