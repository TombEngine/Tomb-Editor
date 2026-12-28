using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Infrastructure;
using static WadTool.Tests.Features.Dialogs.SkeletonEditor.SkeletonEditorRig;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>A vertex names the bones that move it by their numbers. It follows the same bones after the skeleton editor adds, moves or deletes one.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SkeletonEditorWeightsTests
{
    [TestMethod]
    [DataRow("add")]
    [DataRow("up")]
    [DataRow("down")]
    public void EveryVertexFollowsTheSameBonesAfterABoneIsAddedOrMoved(string edit)
    {
        RunWithWeights((host, editor, panel) =>
        {
            List<string> before = Describe(editor, panel);

            EditBone(host, editor, panel, 1, edit);

            CollectionAssert.AreEqual(before, Describe(editor, panel));
            editor.SaveCommand.Execute(null);

            var saved = host.Wads.Destination!.Moveables[ChainId];

            CollectionAssert.AreEqual(before, Describe(saved, [.. saved.Bones.Select(static bone => bone.Name)]));
        });
    }

    [TestMethod]
    [DataRow(0, "Spine")]
    [DataRow(1, "Root")]
    [DataRow(3, "ArmLeft")]
    public void AVertexOfADeletedBoneFollowsItsParent_OrTheNewRoot(int deleted, string heir)
    {
        RunWithWeights((_, editor, panel) =>
        {
            List<string> before = Describe(editor, panel, bone => bone == panel.Skeleton[deleted].Bone.Name ? heir : bone, panel.Skeleton[deleted]);

            Delete(editor, panel.Skeleton[deleted]);

            CollectionAssert.AreEqual(before, Describe(editor, panel));
        });
    }

    [TestMethod]
    public void UndoAndRedoBringTheWeightsBackExactly()
    {
        RunWithWeights((host, editor, panel) =>
        {
            UndoSteps.Check(editor.History.UndoCommand, editor.History.RedoCommand, () => DescribeNumbers(editor, panel),
                () => EditBone(host, editor, panel, 1, "down"),
                () => EditBone(host, editor, panel, 0, "add"),
                () => Delete(editor, panel.Skeleton[2]),
                () => EditBone(host, editor, panel, 2, "up"),
                () => Delete(editor, panel.Skeleton[0]));
        });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheMeshesThatOthersHoldStayAsTheyWere(bool save)
    {
        RunWithWeights((host, editor, panel) =>
        {
            // The undo list of the wad holds the moveable as it was, and another moveable has the same skin and the same mesh.
            var wad = host.Wads.Destination!;
            var opened = wad.Moveables[ChainId];
            var other = new WadMoveable(new WadMoveableId(900)) { Skin = opened.Skin };
            other.Bones.Add(new WadBone { Name = "Root", Mesh = opened.Bones[1].Mesh });
            wad.Moveables.Add(other.Id, other);

            Hash[] before = [.. opened.Meshes.Append(opened.Skin!).Select(static mesh => mesh.Hash)];

            EditBone(host, editor, panel, 0, "add");
            EditBone(host, editor, panel, 2, "up");
            Delete(editor, panel.Skeleton[3]);

            using (var answer = new MessageBoxAnswer(save ? "Yes" : "No"))
                editor.CancelCommand.Execute(null);

            CollectionAssert.AreEqual(before, opened.Meshes.Append(opened.Skin!).Select(static mesh => mesh.Hash).ToArray());
            Assert.AreSame(opened.Skin, other.Skin);
            Assert.AreEqual(!save, ReferenceEquals(opened, wad.Moveables[ChainId]));
        });
    }

    [TestMethod]
    public void ABoneMovedAwayAndBackLeavesNothingToSave_ButOneMovedAwayDoes()
    {
        RunWithWeights((host, editor, panel) =>
        {
            WadMesh skin = editor.WorkingMoveable.Skin!;

            EditBone(host, editor, panel, 1, "down");
            Assert.IsNotNull(CloseWithCancel(editor));

            EditBone(host, editor, panel, 2, "up");
            Assert.AreNotSame(skin, editor.WorkingMoveable.Skin);
            Assert.IsNull(CloseWithCancel(editor));

            EditBone(host, editor, panel, 1, "add");
            Assert.IsNotNull(CloseWithCancel(editor));

            Delete(editor, panel.Skeleton[2]);
            Assert.IsNull(CloseWithCancel(editor));
        });
    }

    // Returns the question about unsaved changes, or null when none came.
    private static string? CloseWithCancel(SkeletonEditorWindowViewModel editor)
    {
        using var answer = new MessageBoxAnswer("Cancel");
        editor.CanClose();

        return answer.Text;
    }

    private static string DescribeNumbers(SkeletonEditorWindowViewModel editor, PanelRenderingSkeleton panel)
        => string.Join(Environment.NewLine, panel.Skeleton.Select(static node => node.Bone.Mesh).Append(editor.WorkingMoveable.Skin!)
            .Select(static mesh => mesh.Name + ": " + string.Join(" | ", mesh.VertexWeights.Select(static weight => string.Join(' ', weight.Index) + " " + string.Join(' ', weight.Weight)))));

    // The bones and strengths that move each vertex, by the names of the bones: the skin first, then each mesh of a bone that has weights.
    private static List<string> Describe(SkeletonEditorWindowViewModel editor, PanelRenderingSkeleton panel, Func<string, string>? rename = null, WadMeshBoneNode? without = null)
    {
        string[] bones = [.. panel.Skeleton.Select(static node => node.Bone.Name)];

        return Describe(editor.WorkingMoveable.Skin!, panel.Skeleton.Where(node => node != without).Select(static node => node.Bone.Mesh), bones, rename);
    }

    private static List<string> Describe(WadMoveable moveable, string[] bones)
        => Describe(moveable.Skin!, moveable.Meshes, bones, null);

    private static List<string> Describe(WadMesh skin, IEnumerable<WadMesh> meshes, string[] bones, Func<string, string>? rename)
    {
        return [.. meshes.Where(static mesh => mesh.VertexWeights.Count > 0).OrderBy(static mesh => mesh.Name).Prepend(skin)
            .SelectMany(mesh => mesh.VertexWeights.Select(weight => mesh.Name + ": " + Text(weight)))];

        string Text(VertexWeight weight)
            => string.Join(", ", weight.Index.Zip(weight.Weight, (bone, strength) => (Bone: rename?.Invoke(bones[bone]) ?? bones[bone], Strength: strength))
                .Where(static slot => slot.Strength > 0.0f)
                .GroupBy(static slot => slot.Bone, static slot => slot.Strength)
                .OrderBy(static slot => slot.Key)
                .Select(static slot => slot.Key + " " + slot.Sum()));
    }

    private static void EditBone(WadToolTestHost host, SkeletonEditorWindowViewModel editor, PanelRenderingSkeleton panel, int bone, string edit)
    {
        Select(editor, panel.Skeleton[bone]);
        host.Editors.ChosenMesh = host.Wads.Destination!.Statics.Values[0].Mesh;

        var command = edit switch
        {
            "add" => editor.AddChildBoneFromWad2Command,
            "up" => editor.MoveBoneUpCommand,
            _ => editor.MoveBoneDownCommand
        };

        command.Execute(null);
    }

    // The chain has a skin, and one mesh of a bone has weights too.
    private static void RunWithWeights(Action<WadToolTestHost, SkeletonEditorWindowViewModel, PanelRenderingSkeleton> body)
    {
        Run(body, change: static wad =>
        {
            var moveable = wad.Moveables[ChainId];
            var skin = moveable.Bones[0].Mesh.Clone();

            Assert.IsTrue(moveable.Bones[1].Mesh.HasWeights);
            skin.Name = "Skin";

            // Every bone moves some vertices, alone or with the next one.
            skin.VertexWeights = [.. Enumerable.Range(0, skin.VertexPositions.Count).Select(static vertex => new VertexWeight
            {
                Index = [vertex % 4, (vertex + 1) % 4, 0, 0],
                Weight = vertex < 4 ? [1.0f, 0.0f, 0.0f, 0.0f] : [0.75f, 0.25f, 0.0f, 0.0f]
            })];

            moveable.Skin = skin;
        });
    }
}
