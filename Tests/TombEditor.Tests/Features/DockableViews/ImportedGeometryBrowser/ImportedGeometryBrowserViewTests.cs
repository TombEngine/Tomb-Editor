using System.IO;
using System.Numerics;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Controls;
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
            var editor = rig.Editor;
            var settings = editor.Level.Settings;
            var directory = Directory.CreateTempSubdirectory();
            settings.Wads.Clear();
            settings.ImportedGeometries.Clear();
            editor.ChosenItems = [];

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
                    editor.LoadedWadsChange(false);
                }

                int activations = 0;

                rig.Window.importedGeometryBrowserView.ActivationRequested += (_, _) => activations++;
                editor.LoadedImportedGeometriesChange(false);
                Assert.AreEqual(0, activations, "Loading a model does not bring the panel to the front, also when its model is chosen.");

                CommandHandler.GetCommand("AddImportedGeometry").Execute(new CommandArgs(null, editor.Service<LevelSession>()));
                var placed = (ImportedGeometryInstance)((EditorActionPlace)editor.Action).CreateInstance(editor.Level, editor.SelectedRoom);
                editor.Action = null;

                Assert.AreSame(geometry, placed.Model);
                Assert.IsInstanceOfType(editor.ChosenItems.Single(), withItem ? typeof(WadMoveable) : typeof(ImportedGeometry));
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
            TestPanels.Of(rig.Editor).Attach(view);
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                view.InitializeRendering();
                var settings = rig.Editor.Level.Settings;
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

                rig.Editor.LoadedImportedGeometriesChange(false);
                var selected = settings.ImportedGeometries.Last();
                rig.Editor.ChosenItems = [selected];
                Assert.AreSame(selected, preview.CurrentObject);
                Assert.IsNotNull(selected.LoadedModel);

                // The list still shows the geometry after an item of another browser is chosen, and the button places what the list shows.
                rig.Editor.ChosenItems = [new WadStatic(new WadStaticId(0))];
                ((ImportedGeometryBrowserViewModel)view.DataContext).AddCommand.Execute(null);
                var placed = (ImportedGeometryInstance)((EditorActionPlace)rig.Editor.Action).CreateInstance(rig.Editor.Level, rig.Editor.SelectedRoom);
                Assert.AreSame(selected, placed.Model);
                rig.Editor.Action = null;

                var center = selected.LoadedModel.Meshes.Single().BoundingBox.Center;
                Assert.AreEqual(center, preview.Camera.GetTarget());

                preview.Camera.MoveCameraLinear(Vector3.UnitX * 100);
                var panned = preview.Camera.GetTarget();
                rig.Editor.ChosenItems = [new WadStatic(new WadStaticId(0))];
                Assert.AreEqual(panned, preview.Camera.GetTarget());

                rig.Editor.ChosenItems = [selected];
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
