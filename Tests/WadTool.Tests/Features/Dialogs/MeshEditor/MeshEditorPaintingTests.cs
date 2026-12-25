using System.Linq;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>
/// A stroke over many vertices of a large mesh stays quick: the viewport builds the mesh again only for a change of its shape. The bounds tell, since they are measured again with the mesh.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorPaintingTests
{
    [TestMethod]
    [DataRow(MeshEditingMode.VertexColorsAndNormals)]
    [DataRow(MeshEditingMode.VertexWeights)]
    [DataRow(MeshEditingMode.VertexRemap)]
    public void TheNextVertexOfAStroke_DoesNotBuildTheMeshAgain(MeshEditingMode mode)
        => Run((editor, panel) =>
        {
            editor.EditingModeIndex = (int)mode - 1;
            panel.CurrentElement = 0;
            BoundingSphere measured = panel.GeometryBounds;
            panel.Mesh.VertexPositions[0] += new Vector3(4096.0f);

            panel.CurrentElement = 1;

            Assert.AreEqual(measured, panel.GeometryBounds);
            Assert.AreEqual(mode == MeshEditingMode.VertexRemap, editor.VertexTools.RemapEnabled);

            if (mode == MeshEditingMode.VertexColorsAndNormals)
                Assert.AreEqual(panel.Mesh.VertexColors[0], panel.Mesh.VertexColors[1], "Both have the shade of the field.");

            editor.Wireframe = !editor.Wireframe;

            Assert.AreNotEqual(measured, panel.GeometryBounds, "Another view builds the mesh again.");
        });

    private static void Run(Action<MeshEditorWindowViewModel, PanelRenderingMesh> body)
        => StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            wad.Statics.Add(new WadStaticId(0), WadFixture.Static(0, WadFixture.CheckerTexture(32, 32), WadMeshLightingType.Normals));
            scope.Wads.Destination = wad;

            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            var view = new MeshEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 1000.0, 700.0);
            editor.SelectTreeNode(editor.Tree.Leaves.First());

            body(editor, (PanelRenderingMesh)typeof(MeshEditorWindow).GetField("_panelMesh", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!);
        }));
}
