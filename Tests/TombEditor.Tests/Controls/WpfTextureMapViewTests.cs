using DarkUI.WPF.CustomControls;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.TexturePanel;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;

namespace TombEditor.Tests.Controls;

[TestClass]
public class WpfTextureMapViewTests
{
    [TestMethod]
    public void MissingTextureMessageStaysInsideNarrowPanelsAfterResize()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new MissingTextureView { Background = Brushes.Black, Foreground = Brushes.White };

            foreach (int width in new[] { 284, 160, 480 })
            {
                const int height = 180;
                var size = new Size(width, height);
                view.Measure(size);
                view.Arrange(new Rect(size));
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(view);
                var pixels = new int[width * height];
                bitmap.CopyPixels(pixels, width * sizeof(int), 0);
                var ink = Enumerable.Range(0, pixels.Length).Where(i => (pixels[i] & 0xFFFFFF) != 0).ToArray();
                Assert.IsTrue(ink.Length > 0);
                Assert.IsTrue(ink.All(i => i % width > 0 && i % width < width - 1));
                Assert.IsTrue(ink.All(i => i / width > 0 && i / width < height - 1));
            }
        });
    }

    [TestMethod]
    public void MissingTextureOverlayKeepsTheReplacementMessageInsideTheMap()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = (TexturePanelView)rig.Window.FindName("texturePanelView");
            var model = (TexturePanelViewModel)view.DataContext;
            var map = (MainTextureMapView)view.FindName("MapView");
            var overlay = (EmptyState)VisualTreeHelper.GetChild(map, 0);
            var path = Path.Combine(Path.GetTempPath(), new string('M', 100), "default.png");
            var texture = new LevelTexture(rig.Workspace.Level.Settings, path);
            var available = rig.Workspace.Level.Settings.Textures.First(item => item.IsAvailable);
            rig.Workspace.Level.Settings.Textures.Add(texture);
            rig.Workspace.Document.AnnounceLoadedTexturesChange(texture, watchFiles: false);

            // The window of the test is never shown, so nothing lays out the map but these calls.
            void LayOut(Size size)
            {
                map.Measure(size);
                map.Arrange(new Rect(size));
                map.UpdateLayout();
            }

            foreach (int width in new[] { 284, 160, 480 })
            {
                var size = new Size(width, 180);
                LayOut(size);
                Assert.AreEqual(Visibility.Visible, overlay.Visibility);
                Assert.IsFalse(overlay.IsHitTestVisible);
                StringAssert.Contains(overlay.Message, "default");
                StringAssert.Contains(map.ToolTip as string, path);
                var text = (TextBlock)overlay.Template.FindName("MessageText", overlay);
                var bounds = text.TransformToAncestor(map).TransformBounds(new Rect(text.RenderSize));
                Assert.IsTrue(new Rect(size).Contains(bounds), $"bounds={bounds}, map={size}");
            }

            // The message changes with the texture, not in the next layout pass, which would keep the size of the old text.
            model.SelectedTexture = available;
            Assert.AreEqual(Visibility.Collapsed, overlay.Visibility);
            LayOut(new Size(480, 180));
            Assert.AreEqual(Visibility.Collapsed, overlay.Visibility);
            Assert.IsNull(map.ToolTip);
            Assert.AreSame(available, map.VisibleTexture);
        });
    }

    [TestMethod]
    public void TheListShowsTheNewNameOfATextureWhoseFileWasReplaced()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = (TexturePanelView)rig.Window.FindName("texturePanelView");
            var model = (TexturePanelViewModel)view.DataContext;
            var list = (SearchableComboBox)view.FindName("TexturesCombo");
            var settings = rig.Workspace.Level.Settings;
            var texture = new LevelTexture(settings, Path.Combine(Path.GetTempPath(), "missing", "old.png"));

            // The view gets its view model after its controls are made, so WPF connects their bindings when the dispatcher runs.
            SurfaceRig.Pump();

            settings.Textures.Add(texture);
            rig.Workspace.Document.AnnounceLoadedTexturesChange(texture, watchFiles: false);
            SurfaceRig.Pump();
            Assert.AreSame(texture, model.SelectedTexture);
            Assert.AreSame(model.SelectedEntry, list.SelectedItem, "The list is connected to the view model.");
            StringAssert.StartsWith(list.SelectionBoxItem.ToString(), "old (at ");

            texture.SetPath(settings, Path.Combine(Path.GetTempPath(), "missing", "new.png"));
            rig.Workspace.Document.AnnounceLoadedTexturesChange(watchFiles: false);
            SurfaceRig.Pump();

            Assert.AreSame(texture, model.SelectedTexture, "The replaced texture stays selected.");
            StringAssert.StartsWith(list.SelectionBoxItem.ToString(), "new (at ");
            Assert.AreEqual(1, model.Textures.Count(entry => entry.Texture == texture));
        });
    }

    private sealed class MissingTextureView : WpfTextureMapView
    {
        protected override string GetMissingTextureMessage() =>
            "Texture file 'default' was not found!\nClick here to choose a replacement.\n\nPath: " + new string('M', 100);
    }
}
