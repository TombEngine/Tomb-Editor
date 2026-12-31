using CommunityToolkit.Mvvm.Input;
using System;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>The undo steps of the mesh editor: they stay when another mesh is selected, and each says which mesh it changes.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorUndoTests
{
    [TestMethod]
    public void EveryChangeIsOneStep_AlsoInSeveralMeshes()
    {
        Run((editor, wad, _, _) =>
        {
            MeshEditorTreeNode[] nodes = [.. editor.Tree.Leaves];
            Texture shared = wad.Statics.Values[0].Mesh.Polys[0].Texture.Texture;
            var replacement = WadFixture.StripeTexture(32, 32);

            // The buttons follow UndoEnabled, not the command.
            var undo = new RelayCommand(() => editor.UndoCommand.Execute(null), () => editor.UndoEnabled);

            UndoSteps.Check(undo, editor.RedoCommand, () => Describe(wad),
                () => editor.Hidden = !editor.Hidden,
                () => Edit(editor, nodes[1], () => editor.Sphere.SphereRadius = 700),
                () => Edit(editor, nodes[2], () => editor.TextureList.ReplaceInAllMeshes(shared, replacement)),
                () => Edit(editor, nodes[0], () => editor.Sphere.SphereX = 12),
                () => Edit(editor, nodes[1], () => editor.Hidden = !editor.Hidden),
                () => editor.Hidden = !editor.Hidden);
        });
    }

    [TestMethod]
    public void AnUndoSelectsTheMeshThatItChanges_AndSoDoesARedo()
    {
        Run((editor, _, panel, view) =>
        {
            MeshEditorTreeNode[] nodes = [.. editor.Tree.Leaves];
            var tree = (TreeView)view.FindName("meshTree");

            editor.Sphere.SphereRadius = 700;
            Select(editor, nodes[1]);
            editor.Hidden = true;
            Select(editor, nodes[2]);
            Assert.IsTrue(editor.UndoEnabled);

            foreach ((ICommand command, int expected) in new (ICommand, int)[] { (editor.UndoCommand, 1), (editor.UndoCommand, 0), (editor.RedoCommand, 0), (editor.RedoCommand, 1) })
            {
                command.Execute(null);
                InputWindow.Flush();

                Assert.AreSame(nodes[expected].WadMesh, panel.Mesh);
                Assert.AreSame(nodes[expected], editor.Tree.CurrentNode);
                Assert.AreSame(nodes[expected], tree.SelectedItem);
            }

            Assert.IsTrue(editor.Hidden, "The box shows the mesh that is selected again.");
        });
    }

    [TestMethod]
    public void AnUndoReachesEveryObjectThatSharesTheMesh()
    {
        Run((editor, wad, _, _) =>
        {
            float before = wad.Statics.Values[3].Mesh.BoundingSphere.Radius;
            Assert.AreSame(wad.Statics.Values[0].Mesh, wad.Statics.Values[3].Mesh);

            editor.Sphere.SphereRadius = 700;
            Assert.AreEqual(700.0f, wad.Statics.Values[3].Mesh.BoundingSphere.Radius);

            editor.UndoCommand.Execute(null);

            Assert.AreEqual(before, wad.Statics.Values[0].Mesh.BoundingSphere.Radius);
            Assert.AreSame(wad.Statics.Values[0].Mesh, wad.Statics.Values[3].Mesh);
        });
    }

    [TestMethod]
    public void ATextureThatNoFaceUsesIsReplacedWithoutAStep_AndTheUndoShowsTheTextureThatTheFacesHaveAgain()
    {
        Run((editor, wad, panel, view) =>
        {
            var map = PanelOf<PanelTextureMap>(view, "_panelTextureMap");
            TextureArea area = panel.Mesh.Polys[0].Texture;
            var replacement = WadFixture.StripeTexture(32, 32);

            editor.TextureList.ReplaceInAllMeshes(WadFixture.StripeTexture(8, 8), replacement);
            Assert.IsFalse(editor.UndoEnabled);

            editor.TextureList.ReplaceInAllMeshes(area.Texture, replacement);
            CollectionAssert.Contains(editor.TextureList.Textures, replacement);
            Assert.IsTrue(panel.Mesh.Polys.All(face => ReferenceEquals(face.Texture.Texture, replacement)));

            map.SelectedTexture = panel.Mesh.Polys[0].Texture;
            editor.UndoCommand.Execute(null);

            CollectionAssert.Contains(editor.TextureList.Textures, area.Texture);
            CollectionAssert.DoesNotContain(editor.TextureList.Textures, replacement);
            Assert.AreSame(area.Texture, panel.Mesh.Polys[0].Texture.Texture);
        });
    }

    private static void Edit(MeshEditorWindowViewModel editor, MeshEditorTreeNode node, Action edit)
    {
        Select(editor, node);
        edit();
    }

    private static void Select(MeshEditorWindowViewModel editor, MeshEditorTreeNode node)
    {
        editor.Tree.Select(node);
        InputWindow.Flush();
        Assert.AreSame(node, editor.Tree.CurrentNode);
    }

    private static string Describe(Wad2 wad)
        => string.Join(Environment.NewLine, wad.Statics.Values.Select(static item =>
            $"{item.Mesh.Hidden} {item.Mesh.BoundingSphere.Center} {item.Mesh.BoundingSphere.Radius} {string.Join(' ', item.Mesh.Polys.Select(static face => face.Texture.Texture.GetHashCode()))}"));

    private static T PanelOf<T>(MeshEditorWindow view, string field)
        => (T)typeof(MeshEditorWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

    // Four statics: the first three have a mesh of their own, with the same texture in the first two, and the last one shares the mesh of the first.
    private static void Run(Action<MeshEditorWindowViewModel, Wad2, PanelRenderingMesh, MeshEditorWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            WadTexture shared = WadFixture.CheckerTexture(32, 32);

            for (uint i = 0; i < 4; i++)
                wad.Statics.Add(new WadStaticId(i), WadFixture.Static(i, i == 2 ? WadFixture.GradientTexture(32, 32) : shared, WadMeshLightingType.Normals));

            wad.Statics.Values[3].Mesh = wad.Statics.Values[0].Mesh;
            scope.Wads.Destination = wad;

            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            var view = new MeshEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 1000.0, 700.0);
            Select(editor, editor.Tree.Leaves.First());

            body(editor, wad, PanelOf<PanelRenderingMesh>(view, "_panelMesh"), view);
        }));
    }
}
