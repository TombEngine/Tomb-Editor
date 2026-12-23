using System.Numerics;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.DockableViews.ItemBrowser;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Features.DockableViews.ItemBrowser;

[TestClass]
public sealed class ItemBrowserViewTests
{
    [TestMethod]
    public void PreviewKeepsItsCameraAcrossGeometrySelectionsAndClearsWithTheItem()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new ItemBrowserView();

            try
            {
                var model = (ItemBrowserViewModel)view.DataContext;
                var preview = (EditorItemPreview)((Border)((ResourcePreviewView)view.FindName("PreviewView")).FindName("PreviewHost")).Child;
                var item = new WadStatic(new WadStaticId(0));
                var entry = new ItemBrowserEntry(item, rig.Editor.Level.Settings.GameVersion);
                model.Items.Add(entry);
                model.SelectedItem = entry;
                Assert.AreSame(item, preview.CurrentObject);

                var center = preview.Camera.GetTarget();
                preview.Camera.MoveCameraLinear(Vector3.UnitX * 100);
                var panned = preview.Camera.GetTarget();
                rig.Editor.ChosenItems = [new ImportedGeometry()];
                Assert.AreEqual(panned, preview.Camera.GetTarget());

                // The list still shows the item after an imported geometry is chosen, and the button places what the list shows.
                model.AddCommand.Execute(null);
                var placed = (StaticInstance)((EditorActionPlace)rig.Editor.Action).CreateInstance(rig.Editor.Level, rig.Editor.SelectedRoom);
                Assert.AreEqual(item.Id, placed.WadObjectId);
                rig.Editor.Action = null;

                rig.Editor.ChosenItems = [item];
                Assert.AreEqual(center, preview.Camera.GetTarget());

                model.SelectedItem = null;
                Assert.IsNull(preview.CurrentObject);
            }
            finally
            {
                view.Cleanup();
            }
        });
    }
}
