using System;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>The keys of the mesh editor: the box of the vertex number after a pick, and the key that turns the texture.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorKeyTests
{
    [TestMethod]
    public void APickedVertexGivesTheFocusToTheBoxOfItsNumber_WhereTheKeysOfTheMeshStillWork()
    {
        Run((editor, view, window) =>
        {
            PanelRenderingMesh panel = PanelOf<PanelRenderingMesh>(view, "_panelMesh");
            editor.EditingModeIndex = (int)MeshEditingMode.VertexRemap - 1;
            InputWindow.Flush();

            panel.CurrentElement = 1;
            InputWindow.Flush();

            var box = (NumericUpDown)view.FindName("vertexNumberBox");
            Assert.IsTrue(box.IsKeyboardFocusWithin);
            Assert.AreEqual(box.TextBox!.Text, box.TextBox.SelectedText, "Typing replaces the number.");

            Assert.IsFalse(window.Press(Key.D5), "A digit goes to the box.");
            Assert.IsTrue(window.Press(Key.Escape));
            Assert.AreEqual(-1, panel.CurrentElement, "Escape clears the picked vertex.");
        });
    }

    [TestMethod]
    [DataRow(Key.Oem5)]
    [DataRow(Key.OemBackslash)]
    public void BothBackslashKeysTurnTheTexture(Key key)
    {
        Run((editor, view, window) =>
        {
            PanelTextureMap map = PanelOf<PanelTextureMap>(view, "_panelTextureMap");
            editor.EditingModeIndex = (int)MeshEditingMode.FaceAttributes - 1;
            map.VisibleTexture = WadFixture.CheckerTexture(32, 32);
            InputWindow.Focus(InputWindow.Find<TreeViewItem>(view).First());

            Assert.IsTrue(window.Press(key));
        });
    }

    private static T PanelOf<T>(MeshEditorWindow view, string field)
        => (T)typeof(MeshEditorWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

    private static void Run(Action<MeshEditorWindowViewModel, MeshEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            wad.Statics.Add(new WadStaticId(1), WadFixture.Static(1, WadFixture.CheckerTexture(32, 32), WadMeshLightingType.Normals));
            scope.Wads.Destination = wad;

            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            var view = new MeshEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 1000.0, 700.0);

            MeshEditorTreeNode mesh = editor.Tree.Leaves.First();
            mesh.IsSelected = true;
            editor.SelectTreeNode(mesh);
            InputWindow.Flush();

            body(editor, view, window);
        }));
    }
}
