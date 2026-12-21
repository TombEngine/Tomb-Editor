using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombLib.Wad;

namespace TombEditor.Tests.Features.DockableViews.ContentBrowser;

[TestClass]
[DoNotParallelize]
public sealed class ContentBrowserViewTests
{
    [TestMethod]
    public void ThumbnailCandidatesFollowWrappedRowsAfterScrollingAndResizing()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);
            using var services = new DialogServiceScope();
            var view = new ContentBrowserView { DataContext = new ContentBrowserViewModel { TileWidth = 100 } };
            var items = Enumerable.Range(0, 100).Select(i => new AssetItemViewModel(
                new WadStatic(new WadStaticId((uint)i)), $"Item {i}", AssetCategory.Statics, "Statics", "Test", false)).ToArray();
            var list = view.AssetListBox;
            list.ItemsSource = items;
            var window = new Window { Content = view, Width = 600, Height = 400, ShowActivated = false, ShowInTaskbar = false, Left = -10000 };

            try
            {
                window.Show();
                window.UpdateLayout();
                var scroll = list.FindVisualDescendant<ScrollViewer>();
                Assert.IsNotNull(scroll);
                Assert.IsTrue(scroll.ScrollableHeight > 0);

                void CheckVisibleRows()
                {
                    window.UpdateLayout();
                    var viewport = new Rect(0, 0, scroll.ViewportWidth, scroll.ViewportHeight);
                    var expected = items.Where(item =>
                    {
                        var tile = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(item);
                        return viewport.IntersectsWith(tile.TransformToAncestor(scroll).TransformBounds(new Rect(tile.RenderSize)));
                    }).ToList();

                    Assert.IsTrue(expected.Count > 0 && expected.Count < items.Length);
                    CollectionAssert.AreEqual(expected, view.GetVisibleItems());
                }

                CheckVisibleRows();
                scroll.ScrollToVerticalOffset(scroll.ScrollableHeight * 0.45);
                CheckVisibleRows();
                window.Width = 430;
                scroll.ScrollToBottom();
                CheckVisibleRows();
            }
            finally
            {
                window.Close();
            }
        });
    }
}
