using Nickelony.Toolkit.Commands;
using System.Numerics;
using TestSupport;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests.Commands;

/// <summary>
/// The commands that change the skeleton of a moveable: the rotations of every key frame follow the bones, one edit is one step, and an edit that would leave a bone without a parent, or a
/// vertex weighted to the wrong bone, is refused.
/// </summary>
/// <remarks>The moveable of the fixture has the bones Root, Spine (push), ArmLeft (push) and ArmRight (pop); the mesh of Spine is weighted to the first three.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class WadSkeletonCommandTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);

    [TestMethod]
    public void TheReadGivesTheParents_AndTheWrittenValuesComeBack()
    {
        var before = Read();
        string dump = Dump();

        CollectionAssert.AreEqual(new int?[] { null, 0, 1, 1 }, before.Bones.Select(static bone => bone.Parent).ToArray());

        var after = Edit(WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(
            s_lara,
            [new BoneValues(1, "Chest", OffsetX: 5, OffsetZ: -32768), new BoneValues(3, Link: WadLinkOpcode.NotUseStack)],
            before.BonesFingerprint));

        Assert.AreEqual(("Chest", 5.0f, -256.0f, -32768.0f, "push"), (after.Bones[1].Name, after.Bones[1].OffsetX, after.Bones[1].OffsetY, after.Bones[1].OffsetZ, after.Bones[1].Link));
        Assert.AreEqual(2, after.Bones[3].Parent);
        Assert.AreNotEqual(before.BonesFingerprint, after.BonesFingerprint);
        AssertOneStep(dump);

        // The fingerprint of the read is of the old bones now.
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, [new BoneValues(1, "Spine")], before.BonesFingerprint));
    }

    [TestMethod]
    public void WhatABoneHasAlreadyIsNoStep()
    {
        _ = Edit(WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, [new BoneValues(1, "Spine", WadLinkOpcode.Push, 0, -256, 0)]));
        _ = Edit(WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 2, 2));

        Assert.AreEqual(0, Steps);
    }

    [TestMethod]
    public void BadValuesOfBonesAreRefused()
    {
        BoneValues[] refused =
        [
            new(4, "No bone"),
            new(1, " "),
            new(1, OffsetX: 32768),
            new(0, Link: WadLinkOpcode.Push),
            new(2, Link: WadLinkOpcode.Pop)
        ];

        // The last one takes the bone that the pop behind it goes back to.
        foreach (var values in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, [values]));

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, []));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, [new BoneValues(1, "A"), new BoneValues(1, "B")]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(new(WadObjectIdArgument.Static, 5), [new BoneValues(0, "A")]));
    }

    [TestMethod]
    public void AnAddedBoneHasACopyOfTheMesh_AndNoRotation()
    {
        string dump = Dump();
        var angles = Angles();

        var after = Edit(WadToolCommandIds.SkeletonAddBone, new AddBoneArguments(s_lara, 3, "Hand", OffsetY: 64, Mesh: new MeshSource(new(WadObjectIdArgument.Static, 5))));

        Assert.AreEqual((5, "Hand", 3, 64.0f, "S5"), (after.Bones.Count, after.Bones[4].Name, after.Bones[4].Parent, after.Bones[4].OffsetY, after.Bones[4].Mesh.Name));
        Assert.AreNotSame(Wad.Statics[new WadStaticId(5)].Mesh, Moveable.Bones[4].Mesh);
        CollectionAssert.AreEqual(angles.Append(Vector3.Zero).ToArray(), Angles());
        AssertOneStep(dump);
    }

    [TestMethod]
    public void ABoneInTheMiddleKeepsTheRotationsOfTheOthers()
    {
        Unweight();

        var angles = Angles();
        var after = Edit(WadToolCommandIds.SkeletonAddBone, new AddBoneArguments(s_lara, 1));

        CollectionAssert.AreEqual(new[] { "Root", "Spine", after.Bones[2].Name, "ArmLeft", "ArmRight" }, after.Bones.Select(static bone => bone.Name).ToArray());
        CollectionAssert.AreEqual(new[] { angles[0], angles[1], Vector3.Zero, angles[2], angles[3] }, Angles());
        Assert.IsTrue(after.Bones[2].Mesh.Vertices > 0, "A bone without a mesh of its own gets the placeholder cube.");
    }

    [TestMethod]
    public void ARemovedAndAMovedBoneTakeTheirRotationsAlong()
    {
        Unweight();

        var angles = Angles();
        var moved = Edit(WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 3, 2));

        CollectionAssert.AreEqual(new[] { "Root", "Spine", "ArmRight", "ArmLeft" }, moved.Bones.Select(static bone => bone.Name).ToArray());
        CollectionAssert.AreEqual(new int?[] { null, 0, 0, 2 }, moved.Bones.Select(static bone => bone.Parent).ToArray(), "Every bone keeps its link.");
        CollectionAssert.AreEqual(new[] { angles[0], angles[1], angles[3], angles[2] }, Angles());

        var removed = Edit(WadToolCommandIds.SkeletonRemoveBone, new RemoveBoneArguments(s_lara, 2, moved.BonesFingerprint));

        Assert.AreEqual(3, removed.Bones.Count);
        CollectionAssert.AreEqual(new[] { angles[0], angles[1], angles[2] }, Angles());
        Assert.AreEqual(2, Steps);
    }

    [TestMethod]
    public void AnEditThatWouldBreakTheSkeletonIsRefused()
    {
        // The mesh of Spine is weighted to the bone 2, which would get another index.
        StringAssert.Contains(AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.SkeletonAddBone, new AddBoneArguments(s_lara, 1)), "weighted");
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 3, 2));
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.SkeletonRemoveBone, new RemoveBoneArguments(s_lara, 2));

        Unweight();

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonAddBone, new AddBoneArguments(s_lara, 3, Mesh: new MeshSource(new(WadObjectIdArgument.Static, 99))));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonRemoveBone, new RemoveBoneArguments(s_lara, 0));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 1, 0));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 1, 4));

        Moveable.Animations[2].KeyFrames[1].Angles.RemoveAt(3);

        StringAssert.Contains(AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonRemoveBone, new RemoveBoneArguments(s_lara, 3)), "Jump");
    }

    [TestMethod]
    public void APopThatWouldFindNothingIsRefused()
    {
        Unweight();

        _ = Edit(WadToolCommandIds.SkeletonSetBones, new SetBonesArguments(s_lara, [new BoneValues(1, Link: WadLinkOpcode.NotUseStack)]));

        // ArmLeft is the only bone that remembers one now, and ArmRight goes back to it.
        StringAssert.Contains(AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonRemoveBone, new RemoveBoneArguments(s_lara, 2)), "ArmRight");
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.SkeletonMoveBone, new MoveBoneArguments(s_lara, 3, 2));
    }

    private WadMoveable Moveable => Wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];

    private void Unweight()
        => Moveable.Bones[1].Mesh.VertexWeights.Clear();

    private Vector3[] Angles()
        => [.. Moveable.Animations[1].KeyFrames[2].Angles.Select(static angle => angle.Rotations)];

    private MoveableDetails Read()
        => Get<ObjectDetails>(WadToolCommandIds.ObjectGet, new ObjectArguments(s_lara)).Moveable!;

    private MoveableDetails Edit(string id, object arguments)
        => Get<ObjectDetails>(id, arguments).Moveable!;
}
