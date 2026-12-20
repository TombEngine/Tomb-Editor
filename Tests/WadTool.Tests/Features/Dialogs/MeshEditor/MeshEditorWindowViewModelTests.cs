using System.Numerics;
using TestSupport;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

[TestClass]
[DoNotParallelize]
public sealed class MeshEditorWindowViewModelTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void ApplyingWeightsToAllRestoresTheOriginalWeightsAndPreviewOnUndo()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            scope.Destination = wad;
            var mesh = new WadMesh
            {
                VertexPositions = [Vector3.Zero, Vector3.UnitX],
                VertexWeights =
                [
                    new VertexWeight { Index = [1, 0, 0, 0], Weight = [1, 0, 0, 0] },
                    new VertexWeight { Index = [2, 1, 0, 0], Weight = [0.75f, 0.25f, 0, 0] }
                ]
            };
            using var panel = new PanelRenderingMesh();
            var editor = new MeshEditorWindowViewModel(scope.Tool, wad, mesh);
            editor.AttachPanels(panel, new PanelTextureMap());

            try
            {
                editor.EditingModeIndex = (int)MeshEditingMode.VertexWeights - 1;
                var original = panel.VisibleMesh.VertexColors.ToArray();
                editor.WeightIndex1 = 3;
                editor.WeightValue1 = 1;
                editor.ApplyWeightsToAllCommand.Execute(null);
                var painted = panel.VisibleMesh.VertexColors.ToArray();
                Assert.AreEqual(3, panel.Mesh.VertexWeights[0].Index[0]);
                Assert.AreEqual(painted[0], painted[1]);

                editor.UndoCommand.Execute(null);
                Assert.AreEqual(1, panel.Mesh.VertexWeights[0].Index[0]);
                Assert.AreEqual(0.75f, panel.Mesh.VertexWeights[1].Weight[0]);
                CollectionAssert.AreEqual(original, panel.VisibleMesh.VertexColors.ToArray());

                editor.RedoCommand.Execute(null);
                Assert.AreEqual(3, panel.Mesh.VertexWeights[1].Index[0]);
                CollectionAssert.AreEqual(painted, panel.VisibleMesh.VertexColors.ToArray());
            }
            finally
            {
                editor.Detach();
            }
        });
    }
}
