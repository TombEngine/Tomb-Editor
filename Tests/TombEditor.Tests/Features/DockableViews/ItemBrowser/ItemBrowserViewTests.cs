using System.Numerics;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Documents;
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
            var workspace = rig.Workspace;
            var settings = workspace.Level.Settings;
            settings.Wads.Clear();
            settings.ImportedGeometries.Clear();
            workspace.Picks.ChooseItems([]);

            ItemBrowserView view = rig.Window.itemBrowserView;
            int activations = 0;
            view.ActivationRequested += (_, _) => activations++;

            var model = (ItemBrowserViewModel)view.DataContext;
            var wad = new Wad2 { GameVersion = settings.GameVersion };

            foreach (uint id in new uint[] { 3, 4 })
                wad.Statics.Add(new WadStaticId(id), new WadStatic(new WadStaticId(id)));

            settings.Wads.Add(InMemoryWad.Create(wad));
            workspace.Document.AnnounceLoadedWadsChange(false);

            Assert.IsNotNull(model.SelectedItem);
            Assert.AreSame(model.SelectedItem.WadObject, workspace.Picks.ChosenItems.Single(), "The commands and the object brush use the item that the list shows.");
            Assert.AreEqual(0, activations, "Loading a wad does not bring the panel to the front.");

            var picked = model.Items.Last(item => item.WadObject is WadStatic);
            model.SelectedItem = picked;
            workspace.Document.AnnounceLoadedWadsChange(false);
            Assert.AreSame(picked.WadObject, workspace.Picks.ChosenItems.Single());
            Assert.AreEqual(1, activations);

            wad.Statics.Remove(((WadStatic)picked.WadObject).Id);
            workspace.Document.AnnounceLoadedWadsChange(false);
            Assert.AreSame(model.SelectedItem.WadObject, workspace.Picks.ChosenItems.Single(), "The chosen item is gone, so the one that is shown takes its place.");

            var geometry = new ImportedGeometry();
            workspace.Picks.ChooseItems([geometry]);
            workspace.Document.AnnounceLoadedWadsChange(false);
            Assert.AreSame(geometry, workspace.Picks.ChosenItems.Single());
        });

    [TestMethod]
    public void PreviewKeepsItsCameraAcrossGeometrySelectionsAndClearsWithTheItem()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new ItemBrowserView();
            TestPanels.Of(rig.Workspace).Attach(view);

            try
            {
                var model = (ItemBrowserViewModel)view.DataContext;
                var preview = (EditorItemPreview)((Border)((ResourcePreviewView)view.FindName("PreviewView")).FindName("PreviewHost")).Child;
                var item = new WadStatic(new WadStaticId(0));
                var entry = new ItemBrowserEntry(item, rig.Workspace.Level.Settings.GameVersion);
                model.Items.Add(entry);
                model.SelectedItem = entry;
                Assert.AreSame(item, preview.CurrentObject);

                var center = preview.Camera.GetTarget();
                preview.Camera.MoveCameraLinear(Vector3.UnitX * 100);
                var panned = preview.Camera.GetTarget();
                rig.Workspace.Picks.ChooseItems([new ImportedGeometry()]);
                Assert.AreEqual(panned, preview.Camera.GetTarget());

                // The list still shows the item after an imported geometry is chosen, and the button places what the list shows.
                model.AddCommand.Execute(null);
                var placed = (StaticInstance)rig.Workspace.StartedAction<EditorActionPlace>().CreateInstance(rig.Workspace.Level, rig.Workspace.Room);
                Assert.AreEqual(item.Id, placed.WadObjectId);
                rig.Workspace.Modes.SetAction(null);

                rig.Workspace.Picks.ChooseItems([item]);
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
