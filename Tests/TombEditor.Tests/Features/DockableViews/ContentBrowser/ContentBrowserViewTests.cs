using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Wad;

namespace TombEditor.Tests.Features.DockableViews.ContentBrowser;

[TestClass]
[DoNotParallelize]
public sealed class ContentBrowserViewTests
{
    [TestMethod]
    public void CachedPixelsFollowTheWadAndBackgroundButSurviveUnrelatedSettings()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);
            using var services = new DialogServiceScope();
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
            var view = new ContentBrowserView();
            view.AttachToEditor(editor, _ => { });

            try
            {
                var model = (ContentBrowserViewModel)view.DataContext;
                var pixels = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4);
                var id = new WadStaticId(1);

                void LoadWad()
                {
                    var settings = editor.Level.Settings;
                    var wad = new Wad2 { GameVersion = settings.GameVersion };
                    wad.Statics.Add(id, new WadStatic(id));
                    settings.Wads.Clear();
                    settings.Wads.Add(InMemoryWad.Create(wad));
                    editor.LoadedWadsChange(false);
                }

                LoadWad();
                var item = model.AllItems.Single();
                model.SetThumbnail(item, pixels);
                editor.Settings.SetAsync(ViewportSettings.ShowExtraBlendingModes, !editor.Settings.Get(ViewportSettings.ShowExtraBlendingModes)).Wait();
                editor.ConfigurationChange();
                Assert.AreSame(pixels, model.AllItems.Single().Thumbnail);

                LoadWad();
                var replacement = model.AllItems.Single();
                Assert.AreNotSame(item.WadObject, replacement.WadObject);
                Assert.IsNull(replacement.Thumbnail);
                model.SetThumbnail(replacement, pixels);
                editor.Settings.SetAsync(ThemeSettings.Background3D, "#102030").Wait();
                editor.ConfigurationChange();
                Assert.IsNull(model.AllItems.Single().Thumbnail);
                Assert.IsFalse(model.HasCachedThumbnail(replacement));
            }
            finally
            {
                view.Cleanup();
            }
        });
    }

    [TestMethod]
    public void AnEmptyBrowserNamesTheWadThatCouldNotBeLoaded()
    {
        StaUiThread.Run(() =>
        {
            using var services = new DialogServiceScope();
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
            var model = new ContentBrowserViewModel();
            LevelSettings settings = editor.Level.Settings;

            settings.Wads.Clear();
            model.RefreshAssets(settings);
            Assert.AreEqual("Click here to load a WAD file.", model.EmptyMessage);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "te-missing-" + Guid.NewGuid().ToString("N"), "lost.wad2");
            settings.Wads.Add(new ReferencedWad(settings, path));
            model.RefreshAssets(settings);
            Assert.IsFalse(model.HasLoadedWads);
            StringAssert.Contains(model.EmptyMessage, path);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void RapidSearchChangesRenderTheFinalVisibleThumbnail()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);
            using var services = new DialogServiceScope();
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
            var view = new ContentBrowserView();
            view.AttachToEditor(editor, _ => { });
            var model = (ContentBrowserViewModel)view.DataContext;
            var window = new Window { Content = view, Width = 600, Height = 400, ShowActivated = false, ShowInTaskbar = false, Left = -10000 };

            try
            {
                foreach (string name in new[] { "Alpha", "Bravo", "Charlie" })
                {
                    var asset = new WadStatic(new WadStaticId((uint)model.AllItems.Count + 1));
                    model.AllItems.Add(new AssetItemViewModel(asset, name, AssetCategory.Statics, "Statics", "Test", false));
                }

                model.SearchText = "Alpha";
                window.Show();

                void WaitForThumbnail(string name)
                {
                    window.UpdateLayout();
                    var item = view.GetVisibleItems().Single();
                    Assert.AreEqual(name, item.Name);

                    if (item.Thumbnail is not null)
                        return;

                    var frame = new DispatcherFrame();
                    var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                    timeout.Tick += (_, _) => frame.Continue = false;
                    item.PropertyChanged += (_, _) =>
                    {
                        if (item.Thumbnail is not null)
                            frame.Continue = false;
                    };
                    timeout.Start();
                    Dispatcher.PushFrame(frame);
                    timeout.Stop();
                    Assert.IsNotNull(item.Thumbnail, name);
                }

                WaitForThumbnail("Alpha");
                model.SearchText = string.Empty;
                window.UpdateLayout();
                model.SearchText = "Bravo";
                WaitForThumbnail("Bravo");
                Assert.IsNotNull(model.AllItems[0].Thumbnail);
                Assert.IsNull(model.AllItems[2].Thumbnail);
            }
            finally
            {
                view.Cleanup();
                window.Close();
            }
        });
    }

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
