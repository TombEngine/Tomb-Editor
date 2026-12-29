using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Controls;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;
using static WadTool.Tests.Features.Dialogs.SkeletonEditor.SkeletonEditorRig;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>The skeleton editor says when the collision boxes of the animations do not fit a new mesh, whichever way the mesh came.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SkeletonEditorBoxWarningTests
{
    [ClassInitialize]
    public static void Initialize(TestContext context)
        => Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

    [TestMethod]
    public void AMeshThatNoLongerFitsTheBoxesIsTold_AndOneThatDoesIsNot()
    {
        RunWithBoxes((host, editor, panel, messages) =>
        {
            WadMesh mesh = panel.Skeleton[0].Bone.Mesh;

            // The same mesh again, and a change of the colors.
            host.Editors.ChosenMesh = mesh;
            editor.ReplaceBoneFromWad2Command.Execute(null);
            host.Editors.OnEditMesh = static edited => { edited.VertexColors[0] = Vector3.Zero; return edited; };
            editor.EditMeshCommand.Execute(null);
            Assert.AreEqual(0, messages.Count);

            host.Editors.ChosenMesh = Scale(mesh, 5.0f);
            editor.ReplaceBoneFromWad2Command.Execute(null);

            Assert.AreEqual(PopupType.Warning, messages.Single().Type);
            StringAssert.Contains(messages[0].Text, "collision boxes");

            // Back to the old size, from the mesh editor.
            messages.Clear();
            host.Editors.OnEditMesh = edited => Scale(edited, 0.2f);
            editor.EditMeshCommand.Execute(null);
            Assert.AreEqual(0, messages.Count);

            host.Editors.OnEditMesh = edited => Scale(edited, 5.0f);
            editor.EditMeshCommand.Execute(null);
            Assert.AreEqual(1, messages.Count);
        });
    }

    [TestMethod]
    public void AModelForAllBonesIsToldInOneMessage()
    {
        RunWithBoxes((_, editor, panel, messages) =>
        {
            editor.ReplaceMeshes([Scale(panel.Skeleton[0].Bone.Mesh, 5.0f)]);

            StringAssert.Contains(messages.Single().Text, "Mesh count is lower");
            StringAssert.Contains(messages[0].Text, "collision boxes");
            Assert.AreEqual(PopupType.Error, messages[0].Type);

            editor.History.UndoCommand.Execute(null);
            messages.Clear();
            editor.ReplaceMeshes([.. panel.Skeleton.Select(static node => Scale(node.Bone.Mesh, 5.0f))]);

            Assert.AreEqual(PopupType.Warning, messages.Single().Type);
        });
    }

    private static WadMesh Scale(WadMesh mesh, float factor)
    {
        mesh = mesh.Clone();
        mesh.VertexPositions = mesh.VertexPositions.ConvertAll(position => position * factor);

        return mesh;
    }

    // The boxes of the chain lie around its meshes.
    private static void RunWithBoxes(Action<WadToolTestHost, SkeletonEditorWindowViewModel, PanelRenderingSkeleton, List<Notification>> body)
    {
        Run((host, editor, panel) =>
        {
            List<Notification> messages = [];
            editor.Notifications.Posted += messages.Add;
            body(host, editor, panel, messages);
        }, change: static wad =>
        {
            WadMoveable moveable = wad.Moveables[ChainId];

            foreach (WadAnimation animation in moveable.Animations)
            {
                var boxes = WadAnimationPoses.CalculateBoxes(wad, moveable, animation.KeyFrames, null);

                for (int i = 0; i < boxes.Count; i++)
                    animation.KeyFrames[i].BoundingBox = boxes[i];
            }
        });
    }
}
