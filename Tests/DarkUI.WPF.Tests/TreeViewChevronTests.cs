using System.IO;
using Path = System.Windows.Shapes.Path;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The expander of the DarkUI tree view (owner item O25): the one chevron of the section headers, pointing right while the node is closed and turned down while it is open. The tree is
/// drawn in Dark and Light to the temp folder for a person to look at.
/// </summary>
[TestClass]
public class TreeViewChevronTests
{
    [TestMethod]
    public void TheExpander_IsTheChevronOfTheSectionHeaders_AndTurnsDownWhenTheNodeIsOpen()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            AlternatingTreeView tree = Build(out AlternatingTreeViewItem open, out AlternatingTreeViewItem closed);

            var closedExpander = ElementKit.FindRequired<ToggleButton>(closed);
            var openExpander = ElementKit.FindRequired<ToggleButton>(open);
            Path closedChevron = ElementKit.FindRequiredPart<Path>(closedExpander, "expandPath");
            Path openChevron = ElementKit.FindRequiredPart<Path>(openExpander, "expandPath");
            var header = ElementKit.FindRequiredPart<Path>(HeaderToggle(), "Chevron");

            Assert.AreEqual(0.0, ((RotateTransform)closedChevron.RenderTransform).Angle, "closed: pointing right");
            Assert.AreEqual(90.0, ((RotateTransform)openChevron.RenderTransform).Angle, "open: turned down");

            foreach (Path chevron in new[] { closedChevron, openChevron })
            {
                Assert.AreEqual(header.Data.ToString(), chevron.Data.ToString(), "The geometry of the section header chevron.");
                Assert.AreEqual(header.StrokeThickness, chevron.StrokeThickness);
                Assert.AreEqual(header.StrokeStartLineCap, chevron.StrokeStartLineCap);
                Assert.AreEqual(header.StrokeEndLineCap, chevron.StrokeEndLineCap);
                Assert.AreEqual(header.StrokeLineJoin, chevron.StrokeLineJoin);
                Assert.AreEqual(header.Width, chevron.Width);
                Assert.AreEqual(header.Height, chevron.Height);
                Assert.IsNull(chevron.Fill, "A stroked chevron, not a filled triangle.");
            }

            Assert.AreEqual(1.4, closedChevron.StrokeThickness, 0.0001);
            Assert.AreEqual(PenLineCap.Round, closedChevron.StrokeStartLineCap);

            open.IsExpanded = false;
            ElementKit.Settle();

            Assert.AreEqual(0.0, ((RotateTransform)openChevron.RenderTransform).Angle, "A node that closes turns the chevron back.");
            Assert.IsNotNull(tree);
        });
    }

    [TestMethod]
    public void TheTreeIsRenderedOnDarkAndLight()
    {
        foreach (Theme theme in new[] { Theme.Dark, Theme.Light })
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                AlternatingTreeView tree = Build(out _, out _);
                var bitmap = new RenderTargetBitmap(720, 360, 96.0 * 3, 96.0 * 3, PixelFormats.Pbgra32);
                var host = new Border { Width = 240, Height = 120, Background = (Brush)Application.Current.Resources["Brush_Background"], Child = tree };

                host.Measure(new Size(240, 120));
                host.Arrange(new Rect(0, 0, 240, 120));
                host.UpdateLayout();
                ElementKit.Settle();
                bitmap.Render(host);

                string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "darkui-theme-renders");

                Directory.CreateDirectory(folder);

                var encoder = new PngBitmapEncoder();

                encoder.Frames.Add(BitmapFrame.Create(bitmap));

                using FileStream stream = File.Create(System.IO.Path.Combine(folder, $"{theme}-treeview-chevron.png"));

                encoder.Save(stream);
            });
        }
    }

    private static AlternatingTreeView Build(out AlternatingTreeViewItem open, out AlternatingTreeViewItem closed)
    {
        var tree = new AlternatingTreeView { Width = 240, Height = 120, Style = ElementKit.FindStyle(typeof(TreeView)) };

        open = new AlternatingTreeViewItem { Header = "Open node", IsExpanded = true };
        closed = new AlternatingTreeViewItem { Header = "Closed node" };

        open.Items.Add(new AlternatingTreeViewItem { Header = "Child" });
        closed.Items.Add(new AlternatingTreeViewItem { Header = "Hidden child" });
        tree.Items.Add(open);
        tree.Items.Add(closed);

        var size = new Size(tree.Width, tree.Height);

        tree.Measure(size);
        tree.Arrange(new Rect(size));
        tree.UpdateLayout();
        ElementKit.Settle();

        return tree;
    }

    private static ToggleButton HeaderToggle()
    {
        var toggle = new ToggleButton { Style = ElementKit.FindStyle("GroupHeaderToggle"), Content = "Ag" };

        toggle.Measure(new Size(100, 40));
        toggle.Arrange(new Rect(0, 0, 100, 40));
        toggle.UpdateLayout();

        return toggle;
    }
}
