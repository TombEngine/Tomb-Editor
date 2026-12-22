using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Utils;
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
    public void FindTextureHighlightsTheLastMeshAndWrapsToTheFirst()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            scope.Wads.Destination = wad;
            var texture = WadFixture.CheckerTexture(32, 32);
            var first = WadFixture.Static(1, texture, default);
            var last = WadFixture.Static(2, texture, default);
            wad.Statics.Add(new WadStaticId(1), first);
            wad.Statics.Add(new WadStaticId(2), last);
            using var panel = new PanelRenderingMesh();
            var map = new PanelTextureMap();
            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            editor.AttachPanels(panel, map);

            try
            {
                editor.EditingModeIndex = (int)MeshEditingMode.FaceAttributes - 1;
                var node = editor.Tree.RootNodes.Last().Children.First().Children.Single();
                node.IsSelected = true;
                editor.SelectTreeNode(node);
                map.VisibleTexture = texture;
                map.SelectedTexture = first.Mesh.Polys[0].Texture;
                editor.FindTextureCommand.Execute(null);
                Assert.AreSame(last.Mesh, panel.Mesh);
                Assert.AreEqual(0, panel.CurrentElement);

                editor.FindTextureCommand.Execute(null);
                Assert.AreSame(first.Mesh, panel.Mesh);
                Assert.AreEqual(0, panel.CurrentElement);
            }
            finally
            {
                editor.Detach();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SwitchingFromAnimatedEffectsToWeightsRestoresBoneColorsBeforePainting()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            scope.Wads.Destination = wad;
            var mesh = new WadMesh
            {
                VertexPositions = [Vector3.Zero, Vector3.UnitX],
                VertexColors = [Vector3.Zero, Vector3.Zero],
                VertexWeights =
                [
                    new VertexWeight { Index = [1, 0, 0, 0], Weight = [1, 0, 0, 0] },
                    new VertexWeight { Index = [2, 0, 0, 0], Weight = [1, 0, 0, 0] }
                ]
            };
            using var panel = new PanelRenderingMesh();
            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration, mesh);
            editor.AttachPanels(panel, new PanelTextureMap());

            try
            {
                editor.EditingModeIndex = (int)MeshEditingMode.VertexWeights - 1;
                var colors = panel.VisibleMesh.VertexColors.ToArray();
                Assert.AreNotEqual(colors[0], colors[1]);

                editor.EditingModeIndex = (int)MeshEditingMode.VertexEffects - 1;
                editor.PreviewActive = true;
                editor.EditingModeIndex = (int)MeshEditingMode.VertexWeights - 1;
                Assert.IsFalse(editor.PreviewActive);
                CollectionAssert.AreEqual(colors, panel.VisibleMesh.VertexColors.ToArray());

                editor.VertexTools.WeightIndex1 = 2;
                editor.VertexTools.WeightValue1 = 1;
                panel.CurrentElement = 0;
                Assert.AreEqual(colors[1], panel.VisibleMesh.VertexColors[0]);
                Assert.AreEqual(colors[1], panel.VisibleMesh.VertexColors[1]);
                Assert.AreEqual(Vector3.Zero, panel.Mesh.VertexColors[0]);

                editor.VertexTools.WeightIndex1 = 63;
                panel.CurrentElement = 0;
                var first = panel.VisibleMesh.VertexColors[0];
                Assert.AreNotEqual(Vector3.Zero, first);

                editor.VertexTools.WeightIndex1 = 127;
                panel.CurrentElement = 0;
                var second = panel.VisibleMesh.VertexColors[0];
                Assert.AreNotEqual(Vector3.Zero, second);
                Assert.AreNotEqual(first, second);

                editor.VertexTools.WeightValue1 = 0.25;
                editor.VertexTools.WeightIndex2 = 63;
                editor.VertexTools.WeightValue2 = 0.75;
                panel.CurrentElement = 0;
                Assert.AreEqual(first * 0.75f + second * 0.25f, panel.VisibleMesh.VertexColors[0]);
            }
            finally
            {
                editor.Detach();
            }
        });
    }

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
            scope.Wads.Destination = wad;
            var mesh = new WadMesh
            {
                VertexPositions = [Vector3.Zero, Vector3.UnitX],
                VertexColors = [Vector3.Zero],
                VertexWeights =
                [
                    new VertexWeight { Index = [1, 0, 0, 0], Weight = [1, 0, 0, 0] },
                    new VertexWeight { Index = [2, 1, 0, 0], Weight = [0.75f, 0.25f, 0, 0] }
                ]
            };
            using var panel = new PanelRenderingMesh();
            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration, mesh);
            editor.AttachPanels(panel, new PanelTextureMap());

            try
            {
                editor.EditingModeIndex = (int)MeshEditingMode.VertexWeights - 1;
                var original = panel.VisibleMesh.VertexColors.ToArray();
                Assert.AreNotEqual(Vector3.Zero, original[0]);

                editor.VertexTools.WeightIndex1 = 3;
                editor.VertexTools.WeightValue1 = 1;
                editor.VertexTools.ApplyWeightsToAllCommand.Execute(null);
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

    [TestMethod]
    public void AddingAnImageThatIsAlreadyListed_SelectsItsEntryAndSaysSo()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MeshEditorAddTexture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);

        try
        {
            var firstPath = Path.Combine(folder, "first.png");
            var secondPath = Path.Combine(folder, "second.png");
            var copyPath = Path.Combine(folder, "copy of first.png");
            WadFixture.CheckerTexture(16, 16).Image.SaveToFile(firstPath);
            WadFixture.StripeTexture(16, 16).Image.SaveToFile(secondPath);
            File.Copy(firstPath, copyPath);

            StaUiThread.Run(() =>
            {
                using var scope = new ToolScope();
                var wad = new Wad2();
                scope.Wads.Destination = wad;
                var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
                var messages = new List<(string Text, PopupType Type)>();
                editor.Notifications.Posted += notification => messages.Add((notification.Text, notification.Type));

                editor.TextureList.AddTextureFiles([firstPath, secondPath], isExternal: false);
                var first = editor.TextureList.Textures[0];
                Assert.AreEqual(2, editor.TextureList.Textures.Count);
                Assert.AreSame(editor.TextureList.Textures[1], editor.TextureList.SelectedTexture);
                Assert.AreEqual(0, messages.Count);

                editor.TextureList.AddTextureFiles([copyPath], isExternal: false);
                Assert.AreEqual(2, editor.TextureList.Textures.Count);
                Assert.AreSame(first, editor.TextureList.SelectedTexture);
                Assert.AreEqual(1, messages.Count);
                Assert.AreEqual(PopupType.Info, messages[0].Type);
                StringAssert.Contains(messages[0].Text, "copy of first.png");
                StringAssert.Contains(messages[0].Text, first.ToString());
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
