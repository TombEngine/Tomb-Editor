using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>The mesh editor of a wad says when the collision boxes of a moveable do not fit an imported mesh.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorBoxWarningTests
{
    [ClassInitialize]
    public static void Initialize(TestContext context)
        => Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

    [TestMethod]
    public void AnImportedMeshThatNoLongerFitsTheBoxesIsTold_ButNotForAStatic()
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            WadTexture texture = WadFixture.CheckerTexture(32, 32);
            WadMoveable moveable = WadFixture.SimpleMoveable(35, texture, texture);
            List<WadKeyFrame> keyFrames = moveable.Animations[0].KeyFrames;
            var boxes = WadAnimationPoses.CalculateBoxes(wad, moveable, keyFrames, null);

            for (int i = 0; i < keyFrames.Count; i++)
                keyFrames[i].BoundingBox = boxes[i];

            wad.Moveables.Add(moveable.Id, moveable);
            wad.Statics.Add(new WadStaticId(0), WadFixture.Static(0, texture, WadMeshLightingType.Normals));
            scope.Wads.Destination = wad;

            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            var view = new MeshEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 1000.0, 700.0);
            List<Notification> messages = [];
            editor.Notifications.Posted += messages.Add;

            WadMesh mesh = moveable.Bones[1].Mesh.Clone();
            mesh.VertexPositions = mesh.VertexPositions.ConvertAll(static position => position * 5.0f);

            editor.SelectTreeNode(editor.Tree.Leaves.Single(static node => node.ObjectId is WadStaticId));
            editor.TakeImportedMesh(mesh.Clone());
            Assert.AreEqual(0, messages.Count);

            editor.SelectTreeNode(editor.Tree.Leaves.Single(node => node.WadMesh == moveable.Bones[1].Mesh));
            editor.TakeImportedMesh(mesh);

            Assert.AreSame(mesh, wad.Moveables[moveable.Id].Bones[1].Mesh);
            Assert.AreEqual(PopupType.Warning, messages.Single().Type);
            StringAssert.Contains(messages[0].Text, "collision boxes");
        }));
    }
}
