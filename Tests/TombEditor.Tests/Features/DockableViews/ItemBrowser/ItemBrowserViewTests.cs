using System.Numerics;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.DockableViews.ItemBrowser;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Features.DockableViews.ItemBrowser;

[TestClass]
public sealed class ItemBrowserViewTests
{
    [TestMethod]
    public void TheItemThatTheListShowsIsChosenWhenWadsAreLoaded_AndAChoiceOfTheUserStays()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var editor = rig.Editor;
            var settings = editor.Level.Settings;
            settings.Wads.Clear();
            settings.ImportedGeometries.Clear();
            editor.ChosenItems = [];

            ItemBrowserView view = rig.Window.itemBrowserView;
            int activations = 0;
            view.ActivationRequested += (_, _) => activations++;

            var model = (ItemBrowserViewModel)view.DataContext;
            var wad = new Wad2 { GameVersion = settings.GameVersion };

            foreach (uint id in new uint[] { 3, 4 })
                wad.Statics.Add(new WadStaticId(id), new WadStatic(new WadStaticId(id)));

            settings.Wads.Add(InMemoryWad.Create(wad));
            editor.LoadedWadsChange(false);

            Assert.IsNotNull(model.SelectedItem);
            Assert.AreSame(model.SelectedItem.WadObject, editor.ChosenItems.Single(), "The commands and the object brush use the item that the list shows.");
            Assert.AreEqual(0, activations, "Loading a wad does not bring the panel to the front.");

            var picked = model.Items.Last(item => item.WadObject is WadStatic);
            model.SelectedItem = picked;
            editor.LoadedWadsChange(false);
            Assert.AreSame(picked.WadObject, editor.ChosenItems.Single());
            Assert.AreEqual(1, activations);

            wad.Statics.Remove(((WadStatic)picked.WadObject).Id);
            editor.LoadedWadsChange(false);
            Assert.AreSame(model.SelectedItem.WadObject, editor.ChosenItems.Single(), "The chosen item is gone, so the one that is shown takes its place.");

            var geometry = new ImportedGeometry();
            editor.ChosenItems = [geometry];
            editor.LoadedWadsChange(false);
            Assert.AreSame(geometry, editor.ChosenItems.Single());
        });

    [TestMethod]
    public void PreviewKeepsItsCameraAcrossGeometrySelectionsAndClearsWithTheItem()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new ItemBrowserView();
            TestPanels.Of(rig.Editor).Attach(view);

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
