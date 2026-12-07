using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The tab of a collapsed (auto-hide) tool window at the side of the dock: its title has 8 px of room before and after it along the text, on every side, and a long title still trims.
/// </summary>
[TestClass]
public class AnchorTabTests
{
    private const double TextPadding = 8.0;

    [TestMethod]
    [DataRow(AnchorSide.Left)]
    [DataRow(AnchorSide.Right)]
    [DataRow(AnchorSide.Top)]
    [DataRow(AnchorSide.Bottom)]
    public void TheTitle_HasEightPixelsOfRoomBeforeAndAfterIt(AnchorSide side)
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var manager = new DockingManager { Theme = new DarkUIDockTheme(), Layout = CreateLayout(side, "Outline") };
            Window window = CreateWindow(manager);

            try
            {
                window.Show();
                Update(window);
                RenderForReview(manager, side);

                LayoutAnchorControl tab = ElementKit.Descendants(manager).OfType<LayoutAnchorControl>().Single();
                Border border = ElementKit.FindRequired<Border>(tab, candidate => candidate.Name == "Bd");
                TextBlock title = ElementKit.FindRequired<TextBlock>(border);
                Rect bounds = title.TransformToAncestor(border).TransformBounds(new Rect(title.RenderSize));

                Assert.AreEqual(TextPadding, bounds.Left, 0.5, $"{side}: room before the title");
                Assert.AreEqual(TextPadding, border.ActualWidth - bounds.Right, 0.5, $"{side}: room after the title");
            }
            finally
            {
                window.Close();
            }
        });

    [TestMethod]
    public void ALongTitle_GrowsTheTab_AndKeepsItsRoom()
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var manager = new DockingManager { Theme = new DarkUIDockTheme(), Layout = CreateLayout(AnchorSide.Top, new string('W', 60)) };
            Window window = CreateWindow(manager);

            try
            {
                window.Show();
                Update(window);

                LayoutAnchorControl tab = ElementKit.Descendants(manager).OfType<LayoutAnchorControl>().Single();
                TextBlock title = ElementKit.FindRequired<TextBlock>(tab);

                var untrimmed = new TextBlock { Text = title.Text, FontFamily = title.FontFamily, FontSize = title.FontSize, FontWeight = title.FontWeight };
                untrimmed.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

                // AvalonDock stacks the tabs of a side in a panel without a width limit, so a tab is as long as its title and never trims it.
                Assert.AreEqual(untrimmed.DesiredSize.Width, title.ActualWidth, 1.0, "The tab shows the whole title.");
                Assert.IsTrue(title.ActualWidth + (2 * TextPadding) <= tab.ActualWidth + 0.5, "The title keeps its room on both sides.");
            }
            finally
            {
                window.Close();
            }
        });

    private static LayoutRoot CreateLayout(AnchorSide side, string title)
    {
        var documents = new LayoutDocumentPane();

        documents.Children.Add(new LayoutDocument { Title = "Document", Content = new TextBlock { Text = "Document" } });

        var panel = new LayoutPanel();

        panel.Children.Add(documents);

        var group = new LayoutAnchorGroup();

        group.Children.Add(new LayoutAnchorable { Title = title, Content = new TextBlock { Text = title } });

        var root = new LayoutRoot { RootPanel = panel };

        switch (side)
        {
            case AnchorSide.Left:
                root.LeftSide.Children.Add(group);
                break;

            case AnchorSide.Right:
                root.RightSide.Children.Add(group);
                break;

            case AnchorSide.Top:
                root.TopSide.Children.Add(group);
                break;

            default:
                root.BottomSide.Children.Add(group);
                break;
        }

        return root;
    }

    private static Window CreateWindow(DockingManager manager)
        => new()
        {
            Content = manager,
            Width = 260,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

    private static void Update(Window window)
    {
        window.UpdateLayout();
        ElementKit.Settle();
        window.UpdateLayout();
    }

    // The folder in the environment variable receives a picture of the dock for a review by eye; there is none on a normal run.
    private static void RenderForReview(FrameworkElement manager, AnchorSide side)
    {
        string? folder = Environment.GetEnvironmentVariable("DARKUI_ANCHOR_PICTURES");

        if (string.IsNullOrEmpty(folder))
            return;

        var bitmap = new RenderTargetBitmap((int)manager.ActualWidth, (int)manager.ActualHeight, 96.0, 96.0, PixelFormats.Pbgra32);

        bitmap.Render(manager);
        Directory.CreateDirectory(folder);
        ImageFiles.SavePng(bitmap, Path.Combine(folder, $"anchor-{side}.png"));
    }
}
