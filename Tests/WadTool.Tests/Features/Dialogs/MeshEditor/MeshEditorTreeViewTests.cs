using System;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombLib.Wad;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>The search of the mesh list as the user sees it: the match is selected and on the screen although its branch was closed.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorTreeViewTests
{
    [TestMethod]
    public void TheSearchShowsAMatchThatIsInAClosedBranch()
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = Wad();

            // A design time view starts no rendering device.
            LicenseContext previous = LicenseManager.CurrentContext;
            LicenseManager.CurrentContext = new DesigntimeLicenseContext();
            Window? window = null;

            try
            {
                var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
                var view = new MeshEditorWindow { DataContext = editor };
                window = new Window { Content = view, Width = 1000.0, Height = 700.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };
                window.Show();
                Flush();

                editor.Tree.SearchText = "S99";
                editor.Tree.SearchCommand.Execute(null);
                Flush();

                var tree = (TreeView)view.FindName("meshTree");
                var match = editor.Tree.Leaves.Single(static leaf => leaf.Text == "S99");

                Assert.AreSame(match, tree.SelectedItem);

                var row = Rows(tree).Single(item => ReferenceEquals(item.DataContext, match));
                double middle = row.TranslatePoint(new Point(0.0, row.ActualHeight / 2.0), tree).Y;

                Assert.IsTrue(middle > 0.0 && middle < tree.ActualHeight, "The middle of the row is at " + middle + " of " + tree.ActualHeight + ".");
            }
            finally
            {
                window?.Close();
                LicenseManager.CurrentContext = previous;
            }
        });
    }

    private static IEnumerable<TreeViewItem> Rows(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);

            if (child is TreeViewItem row)
                yield return row;

            foreach (TreeViewItem inner in Rows(child))
                yield return inner;
        }
    }

    private static Wad2 Wad()
    {
        var texture = WadFixture.CheckerTexture(32, 32);
        var wad = new Wad2();

        for (uint id = 0; id < 100; id++)
            wad.Statics.Add(new WadStaticId(id), WadFixture.Static(id, texture, WadMeshLightingType.Normals));

        return wad;
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}
