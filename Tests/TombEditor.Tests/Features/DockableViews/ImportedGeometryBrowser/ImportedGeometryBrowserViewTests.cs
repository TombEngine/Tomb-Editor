using System.IO;
using System.Numerics;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Controls;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.ImportedGeometryBrowser;
using TombEditor.Features.DockableViews.ResourcePreview;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Features.DockableViews.ImportedGeometryBrowser;

[TestClass]
public sealed class ImportedGeometryBrowserViewTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheCommandPlacesTheGeometryThatTheListShowsBeforeAnythingWasPicked(bool withItem)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var workspace = rig.Workspace;
            var settings = workspace.Level.Settings;
            var directory = Directory.CreateTempSubdirectory();
            settings.Wads.Clear();
            settings.ImportedGeometries.Clear();
            workspace.Picks.ChooseItems([]);

            try
            {
                var info = ImportedGeometryInfo.Default;
                info.Name = "Mesh";
                info.Path = Path.Combine(directory.FullName, "mesh.obj");
                ImageC.Red.SaveToFile(Path.Combine(directory.FullName, "red.png"));
                File.WriteAllText(Path.Combine(directory.FullName, "mesh.mtl"), "newmtl Red\nmap_Kd red.png\n");
                File.WriteAllText(info.Path, "mtllib mesh.mtl\no Mesh\nusemtl Red\nv 0 0 0\nv 100 0 0\nv 0 100 0\nvt 0 0\nvt 1 0\nvt 0 1\nf 1/1 2/2 3/3\n");
                var geometry = new ImportedGeometry();
                settings.ImportedGeometries.Add(geometry);
                settings.ImportedGeometryUpdate(geometry, info);
                Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());

                if (withItem)
                {
                    InMemoryWad.AddLara(settings);
                    workspace.Document.AnnounceLoadedWadsChange(false);
                }

                int activations = 0;

                rig.Window.importedGeometryBrowserView.ActivationRequested += (_, _) => activations++;
                workspace.Document.AnnounceLoadedImportedGeometriesChange(false);
                Assert.AreEqual(0, activations, "Loading a model does not bring the panel to the front, also when its model is chosen.");

                CommandHandler.GetCommand("AddImportedGeometry").Execute(new CommandArgs(null, workspace.Get<LevelSession>()));
                var placed = (ImportedGeometryInstance)workspace.StartedAction<EditorActionPlace>().CreateInstance(workspace.Level, workspace.Room);
                workspace.Modes.SetAction(null);

                Assert.AreSame(geometry, placed.Model);
                Assert.IsInstanceOfType(workspace.Picks.ChosenItems.Single(), withItem ? typeof(WadMoveable) : typeof(ImportedGeometry));
            }
            finally
            {
                directory.Delete(true);
            }
        });

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ExternalSelectionFramesTheNewGeometryInsteadOfThePreviousOne()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var view = new ImportedGeometryBrowserView();
            TestPanels.Of(rig.Workspace).Attach(view);
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                view.InitializeRendering();
                var settings = rig.Workspace.Level.Settings;
                var preview = (EditorItemPreview)((Border)((ResourcePreviewView)view.FindName("PreviewView")).FindName("PreviewHost")).Child;
                settings.ImportedGeometries.Clear();
                ImageC.Red.SaveToFile(Path.Combine(directory.FullName, "red.png"));
                File.WriteAllText(Path.Combine(directory.FullName, "mesh.mtl"), "newmtl Red\nmap_Kd red.png\n");

                foreach (int offset in new[] { 0, 5000 })
                {
                    var info = ImportedGeometryInfo.Default;
                    info.Name = $"Mesh{offset}";
                    info.Path = Path.Combine(directory.FullName, $"{info.Name}.obj");
                    File.WriteAllText(info.Path, $"""
                        mtllib mesh.mtl
                        o Mesh
                        usemtl Red
                        v {offset} 0 0
                        v {offset + 100} 0 0
                        v {offset} 100 0
                        vt 0 0
                        vt 1 0
                        vt 0 1
                        f 1/1 2/2 3/3
                        """);
                    var geometry = new ImportedGeometry();
                    settings.ImportedGeometries.Add(geometry);
                    settings.ImportedGeometryUpdate(geometry, info);
                    Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
                }

                rig.Workspace.Document.AnnounceLoadedImportedGeometriesChange(false);
                var selected = settings.ImportedGeometries.Last();
                rig.Workspace.Picks.ChooseItems([selected]);
                Assert.AreSame(selected, preview.CurrentObject);
                Assert.IsNotNull(selected.LoadedModel);

                // The list still shows the geometry after an item of another browser is chosen, and the button places what the list shows.
                rig.Workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(0))]);
                ((ImportedGeometryBrowserViewModel)view.DataContext).AddCommand.Execute(null);
                var placed = (ImportedGeometryInstance)rig.Workspace.StartedAction<EditorActionPlace>().CreateInstance(rig.Workspace.Level, rig.Workspace.Room);
                Assert.AreSame(selected, placed.Model);
                rig.Workspace.Modes.SetAction(null);

                var center = selected.LoadedModel.Meshes.Single().BoundingBox.Center;
                Assert.AreEqual(center, preview.Camera.GetTarget());

                preview.Camera.MoveCameraLinear(Vector3.UnitX * 100);
                var panned = preview.Camera.GetTarget();
                rig.Workspace.Picks.ChooseItems([new WadStatic(new WadStaticId(0))]);
                Assert.AreEqual(panned, preview.Camera.GetTarget());

                rig.Workspace.Picks.ChooseItems([selected]);
                Assert.AreEqual(center, preview.Camera.GetTarget());
            }
            finally
            {
                view.Cleanup();
                directory.Delete(true);
            }
        });
    }
}
