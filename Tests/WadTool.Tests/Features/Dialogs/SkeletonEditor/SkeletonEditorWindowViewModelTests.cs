using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Design;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using WadTool.Controls;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>
/// Closing the skeleton editor: an unbalanced bone tree is saved when the user agrees to it, and the editor stays open, with the wad as it was, when the user cancels.
/// Closing it with an edit that is not saved asks what to do with it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SkeletonEditorWindowViewModelTests
{
    private const int DummyBones = 2;

    private static readonly WadMoveableId s_id = new(35);

    [TestMethod]
    public void AnUnbalancedTreeIsSavedWhenTheUserAgrees()
    {
        Run((host, editor) =>
        {
            SetRootOfItsOwn(editor);

            using var answer = new MessageBoxAnswer("OK");
            editor.SaveCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unbalanced");
            Assert.AreEqual(true, editor.DialogResult);
            Assert.AreEqual(WadLinkOpcode.Pop, host.Wads.Destination!.Moveables[s_id].Bones[1].OpCode, "The edit is in the wad.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void CancelingTheQuestionAboutAnUnbalancedTreeKeepsTheEditorOpenAndTheWadAsItWas()
    {
        Run((host, editor) =>
        {
            SetRootOfItsOwn(editor);

            using var answer = new MessageBoxAnswer("Cancel");
            editor.SaveCommand.Execute(null);

            Assert.IsNotNull(answer.Text);
            Assert.IsNull(editor.DialogResult);
            Assert.AreNotEqual(WadLinkOpcode.Pop, host.Wads.Destination!.Moveables[s_id].Bones[1].OpCode);
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    [DataRow("Yes")]
    [DataRow("No")]
    [DataRow("Cancel")]
    public void ClosingWithAnEditAsksWhetherToSaveIt(string button)
    {
        Run((host, editor) =>
        {
            var before = host.Wads.Destination!.Moveables[s_id].Bones[0].Translation;
            editor.TranslationX = before.X + 100.0;

            using var answer = new MessageBoxAnswer(button);
            editor.CancelCommand.Execute(null);

            StringAssert.Contains(answer.Text, "unsaved changes");
            Assert.AreEqual(button switch { "Yes" => true, "No" => false, _ => (bool?)null }, editor.DialogResult);
            Assert.AreEqual(button == "Yes" ? before.X + 100.0f : before.X, host.Wads.Destination!.Moveables[s_id].Bones[0].Translation.X);
            Assert.AreEqual(button == "Yes", host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void ClosingWithoutAnEditAsksNothing()
    {
        Run((_, editor) =>
        {
            using var answer = new MessageBoxAnswer("Cancel");

            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text);
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EditingTheMeshOfABoneKeepsTheLightTypeThatWasSetBefore_AndTheViewShowsBoth(bool forAllBones)
    {
        Run((host, editor, panel) =>
        {
            var before = host.Wads.Destination!.Moveables[s_id].Bones[0].Mesh;
            var node = panel.SelectedNode!;
            bool isDynamic = before.LightingType == WadMeshLightingType.Normals;
            var lightType = isDynamic ? WadMeshLightingType.VertexColors : WadMeshLightingType.Normals;

            editor.LightTypeIndex = isDynamic ? 1 : 0;

            if (forAllBones)
                editor.SetToAllCommand.Execute(null);

            Assert.AreEqual(lightType, node.DisplayMesh.LightingType, "The view shows the light type.");

            host.Editors.OnEditMesh = Move;
            editor.EditMeshCommand.Execute(null);

            Assert.AreSame(node.Bone.Mesh, node.DisplayMesh, "The view shows the edited mesh.");
            editor.SaveCommand.Execute(null);

            var saved = host.Wads.Destination.Moveables[s_id].Bones[0].Mesh;

            Assert.AreEqual(lightType, saved.LightingType);
            Assert.AreEqual(before.VertexPositions[0] + Vector3.UnitX, saved.VertexPositions[0]);
        });
    }

    [TestMethod]
    public void TheSkinIsShownInPlaceOfADummyMesh_ButEditingWorksOnTheMeshOfTheBone()
    {
        RunWithSkin((host, editor, panel) =>
        {
            var wad = host.Wads.Destination!;
            var lara = wad.Moveables[WadMoveableId.Lara];
            string[] skins = [.. wad.Moveables[SkinId].Bones.Select(static bone => bone.Mesh.Name)];
            string dummy = lara.Bones[0].Mesh.Name;

            CollectionAssert.AreEqual(new[] { skins[0], skins[1], lara.Bones[2].Mesh.Name }, panel.Skeleton.ConvertAll(static node => node.DisplayMesh.Name));

            // An editor that is accepted as it opened.
            WadMesh? opened = null;
            host.Editors.OnEditMesh = mesh => opened = mesh;
            editor.EditMeshCommand.Execute(null);

            Assert.AreEqual(dummy, opened?.Name, "The mesh of the bone is edited, not the one that stands in for it.");
            Assert.AreEqual(skins[0], panel.Skeleton[0].DisplayMesh.Name, "The bone still has the dummy mesh.");

            host.Editors.OnEditMesh = Move;
            editor.EditMeshCommand.Execute(null);

            Assert.AreSame(panel.Skeleton[0].Bone.Mesh, panel.Skeleton[0].DisplayMesh, "The edit shows.");

            editor.SaveCommand.Execute(null);

            var saved = wad.Moveables[WadMoveableId.Lara];

            CollectionAssert.AreEqual(lara.Bones.ConvertAll(static bone => bone.Mesh.Name), saved.Bones.ConvertAll(static bone => bone.Mesh.Name));
            Assert.AreEqual(lara.Bones[0].Mesh.VertexPositions[0] + Vector3.UnitX, saved.Bones[0].Mesh.VertexPositions[0]);
            Assert.AreEqual(lara.Bones[1].Mesh.Hash, saved.Bones[1].Mesh.Hash);
        });
    }

    [TestMethod]
    public void AnotherMeshForABoneIsShownAndSaved_AlsoInPlaceOfADummyMesh()
    {
        RunWithSkin((host, editor, panel) =>
        {
            var wad = host.Wads.Destination!;
            var chosen = wad.Statics.Values[0].Mesh;

            host.Editors.ChosenMesh = chosen;
            editor.ReplaceBoneFromWad2Command.Execute(null);

            Assert.AreEqual(chosen.Hash, panel.Skeleton[0].DisplayMesh.Hash);
            StringAssert.Contains(editor.RootNodes[0].Text, chosen.Name);

            // A bone that moves takes its mesh and what stands in for it along.
            string shown = panel.Skeleton[1].DisplayMesh.Name;
            editor.MoveBoneDownCommand.Execute(null);
            Assert.AreEqual(shown, panel.Skeleton[0].DisplayMesh.Name);
            Assert.AreEqual(chosen.Name, panel.Skeleton[1].DisplayMesh.Name);

            editor.SaveCommand.Execute(null);

            Assert.AreEqual(chosen.Hash, wad.Moveables[WadMoveableId.Lara].Bones[1].Mesh.Hash);
            Assert.AreNotSame(chosen, wad.Moveables[WadMoveableId.Lara].Bones[1].Mesh);
        });
    }

    [TestMethod]
    public void EveryChangeOfTheSkeletonIsOneStep_WithTheRotationsOfTheKeyFrames()
    {
        Run((host, editor, panel) =>
        {
            host.Editors.ChosenMesh = host.Wads.Destination!.Statics.Values[0].Mesh;
            host.Editors.OnEditMesh = Move;
            Assert.IsTrue(panel.Skeleton.Count > 2);

            UndoSteps.Check(editor.History.UndoCommand, editor.History.RedoCommand, () => Describe(editor, panel),
                () => editor.AddChildBoneFromWad2Command.Execute(null),
                () => Type(editor, 100.5, 200.75),
                () => editor.TranslationY = -12.0,
                () => editor.LightTypeIndex = 1 - editor.LightTypeIndex,
                () => editor.MoveBoneDownCommand.Execute(null),
                () => editor.TogglePushCommand.Execute(null),
                () => editor.MoveBoneUpCommand.Execute(null),
                () => editor.ReplaceBoneFromWad2Command.Execute(null),
                () => editor.EditMeshCommand.Execute(null),
                () => editor.SetToAllCommand.Execute(null),
                () => editor.ClearSkinCommand.Execute(null),
                () => Delete(editor, panel.Skeleton[1]),
                () => editor.TogglePopCommand.Execute(null),
                () => Drag(editor, panel, new Vector3(10.0f, 0.0f, 0.0f), new Vector3(0.5f, 7.0f, 0.0f)),
                () => Drag(editor, panel, new Vector3(1.0f, 0.0f, 0.0f)));
        });
    }

    [TestMethod]
    public void AnActionThatChangesNothing_LeavesNoStepAndKeepsTheRedo()
    {
        Run((host, editor, panel) =>
        {
            editor.TranslationX += 5.0;
            editor.History.UndoCommand.Execute(null);

            editor.SelectTreeNode(editor.RootNodes[0]);
            editor.MoveBoneUpCommand.Execute(null);

            // An editor of the mesh that is accepted as it opened.
            host.Editors.OnEditMesh = static mesh => mesh;
            editor.EditMeshCommand.Execute(null);

            Assert.IsFalse(editor.History.UndoCommand.CanExecute(null));
            Assert.IsTrue(editor.History.RedoCommand.CanExecute(null));

            using var answer = new MessageBoxAnswer("Cancel");
            Assert.IsTrue(editor.CanClose());
            Assert.IsNull(answer.Text, "The skeleton is as it was opened, so there is nothing to save.");
        });
    }

    [TestMethod]
    public void AnUndoSelectsTheBoneThatWasSelected_AndShowsTheSkinInPlaceOfItsDummyMeshAgain()
    {
        RunWithSkin((host, editor, panel) =>
        {
            string[] shown = [.. panel.Skeleton.Select(static node => node.DisplayMesh.Name)];
            var bone = panel.Skeleton[1];
            Select(editor, bone);
            host.Editors.ChosenMesh = host.Wads.Destination!.Statics.Values[0].Mesh;
            editor.ReplaceBoneFromWad2Command.Execute(null);
            Select(editor, panel.Skeleton[2]);

            editor.History.UndoCommand.Execute(null);

            Assert.AreSame(bone, panel.SelectedNode);
            Assert.AreEqual(bone.Bone.Translation.X, editor.TranslationX);
            CollectionAssert.AreEqual(shown, panel.Skeleton.ConvertAll(static node => node.DisplayMesh.Name));
        });
    }

    [TestMethod]
    public void TheLightTypeForAllReachesABoneThatWasAddedInTheEditor()
    {
        Run((host, editor, panel) =>
        {
            host.Editors.ChosenMesh = host.Wads.Destination!.Statics.Values[0].Mesh;
            editor.AddChildBoneFromWad2Command.Execute(null);
            Select(editor, panel.Skeleton[0]);

            editor.LightTypeIndex = host.Editors.ChosenMesh.LightingType == WadMeshLightingType.Normals ? 1 : 0;
            editor.SetToAllCommand.Execute(null);

            Assert.AreEqual(1, panel.Skeleton.Select(static node => node.Bone.Mesh.LightingType).Distinct().Count());
        });
    }

    // Types numbers into the X field and leaves it.
    private static void Type(SkeletonEditorWindowViewModel editor, params double[] numbers)
    {
        foreach (double number in numbers)
            editor.TranslationX = number;

        editor.History.EndEdit();
    }

    private static void Delete(SkeletonEditorWindowViewModel editor, WadMeshBoneNode bone)
    {
        Select(editor, bone);

        using var answer = new MessageBoxAnswer("Yes");
        editor.DeleteBoneCommand.Execute(null);
    }

    // Moves the selected bone as the gizmo does, between two presses of the button.
    private static void Drag(SkeletonEditorWindowViewModel editor, PanelRenderingSkeleton panel, params Vector3[] moves)
    {
        editor.History.EndEdit();

        foreach (Vector3 move in moves)
        {
            panel.SelectedNode!.Bone.Translation += move;
            panel.OnBoneOffsetMoved();
        }
    }

    private static void Select(SkeletonEditorWindowViewModel editor, WadMeshBoneNode bone)
    {
        BoneTreeNode Find(IEnumerable<BoneTreeNode> nodes)
            => nodes.Select(node => node.BoneNode == bone ? node : Find(node.Children)).FirstOrDefault(static node => node is not null)!;

        editor.SelectTreeNode(Find(editor.RootNodes));
    }

    private static string Describe(SkeletonEditorWindowViewModel editor, PanelRenderingSkeleton panel)
    {
        string Tree(BoneTreeNode node)
            => "(" + node.Text + string.Concat(node.Children.Select(Tree)) + ")";

        string[] lines =
        [
            editor.SkinText,
            .. editor.RootNodes.Select(Tree),
            .. panel.Skeleton.Select(static node => $"{node.Bone.Name} {node.Bone.OpCode} {node.Bone.Translation} {node.Bone.Mesh.VertexPositions[0]} {node.Bone.Mesh.LightingType} {node.GlobalTransform.Translation}"),
            .. editor.WorkingMoveable.Animations.SelectMany(static animation => animation.KeyFrames).Select(static frame => string.Join(' ', frame.Angles.Select(static angle => angle.Rotations)))
        ];

        return string.Join(Environment.NewLine, lines);
    }

    private static WadMoveableId SkinId
        => new(TrCatalog.GetMoveableSkin(TRVersion.Game.TR4, WadMoveableId.Lara.TypeId));

    private static WadMesh Move(WadMesh mesh)
    {
        mesh.VertexPositions[0] += Vector3.UnitX;

        return mesh;
    }

    // Lara of TR4 with the same dummy mesh in her first bones, and her skin.
    private static void RunWithSkin(Action<WadToolTestHost, SkeletonEditorWindowViewModel, PanelRenderingSkeleton> body)
    {
        Run(body, WadMoveableId.Lara, static wad =>
        {
            var texture = WadFixture.GradientTexture(8, 8);
            var lara = new WadMoveable(WadMoveableId.Lara);
            var skin = new WadMoveable(SkinId);

            for (int i = 0; i < DummyBones + 1; i++)
            {
                lara.Bones.Add(CreateBone(i < DummyBones ? "Dummy" : "Own", i < DummyBones ? 1 : 2));
                skin.Bones.Add(CreateBone("Skin" + i, 20 + i));
            }

            wad.Add(lara.Id, lara);
            wad.Add(skin.Id, skin);

            WadBone CreateBone(string mesh, int seed)
                => new() { Name = "Bone", OpCode = WadLinkOpcode.NotUseStack, Mesh = WadFixture.Mesh(mesh, 5, texture, seed, WadMeshLightingType.Normals) };
        });
    }

    // A pop with nothing remembered: the bone hangs on nothing.
    private static void SetRootOfItsOwn(SkeletonEditorWindowViewModel editor)
    {
        editor.SelectTreeNode(editor.RootNodes[0].Children[0]);
        editor.TogglePopCommand.Execute(null);
        Assert.AreEqual(2, editor.RootNodes.Count);
    }

    // The editor over a chain of bones, with a view that draws nothing: a design time view starts no rendering device.
    private static void Run(Action<WadToolTestHost, SkeletonEditorWindowViewModel> body)
        => Run((host, editor, _) => body(host, editor));

    private static void Run(Action<WadToolTestHost, SkeletonEditorWindowViewModel, PanelRenderingSkeleton> body, WadMoveableId? id = null, Action<Wad2>? change = null)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            wad.Moveables[s_id].Bones.ForEach(static bone => bone.OpCode = WadLinkOpcode.NotUseStack);
            change?.Invoke(wad);
            host.Wads.Destination = wad;
            host.Wads.MarkSaved();

            LicenseContext previous = LicenseManager.CurrentContext;
            LicenseManager.CurrentContext = new DesigntimeLicenseContext();

            try
            {
                using var panel = new PanelRenderingSkeleton();
                var editor = new SkeletonEditorWindowViewModel(host.OpenEditor(id ?? s_id), host.Session.Configuration, host.Editors);
                editor.AttachPanel(panel);

                try
                {
                    body(host, editor, panel);
                }
                finally
                {
                    editor.Detach();
                }
            }
            finally
            {
                LicenseManager.CurrentContext = previous;
            }
        });
    }
}
