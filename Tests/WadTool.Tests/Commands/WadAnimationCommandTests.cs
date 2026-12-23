using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using WadTool.Commands;
using WadTool.Documents;
using WadTool.History;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Commands;

/// <summary>
/// The commands that edit the key frames and whole animations, through a command host without a window: what is read back is what was written, an edit is one step of the history that the undo
/// takes back whole, everything that names a frame of the animation follows it, and a refusal changes nothing.
/// </summary>
/// <remarks>The moveable of the fixture has four bones and the animations Stand (rate 2, four key frames), Walk (rate 1, six) and Jump (rate 3, three); Stand leads to Walk, Walk to frame 1 of Jump.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class WadAnimationCommandTests
{
    private const int Stand = 0;
    private const int Walk = 1;
    private const int Jump = 2;

    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);

    private ToolScope _scope = null!;
    private CommandHost _host = null!;

    [TestInitialize]
    public void Initialize()
    {
        _scope = new ToolScope();
        _host = new CommandHost();

        foreach (var contributor in _scope.Services.GetServices<ICommandContributor>().Where(static contributor => contributor is WadContentCommandContributor or WadAnimationCommandContributor))
            _ = _host.Register(contributor.Contributor, contributor.CreateCommands(_host));

        _scope.Wads.Destination = WadFixture.Create();
    }

    [TestCleanup]
    public void Cleanup()
        => _scope.Dispose();

    [TestMethod]
    public void TheKeyFramesRoundTripExactly_AndSendingThemBackIsNoStep()
    {
        // Values that a round trip over radians or over text with too few digits would change.
        var angles = new Vector3(12.345679f, 359.99997f, 0.1f);
        Moveable.Animations[Walk].KeyFrames[2].Angles[3] = new WadKeyFrameRotation { Rotations = angles };

        var page = GetFrames(Walk, limit: 100);

        Assert.AreEqual((6, 0, 0, 1), (page.Total, page.Offset, page.Remaining, page.FrameRate));
        Assert.AreEqual(new BoneRotation(3, angles.X, angles.Y, angles.Z), page.Frames[2].Rotations![3]);
        Assert.AreEqual(new KeyFrameOffset(8, -4, 2), page.Frames[1].Offset);

        var result = Edit(WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, page.Frames, page.Fingerprint, page.FramesFingerprint));

        Assert.IsFalse(result.Changed);
        Assert.AreEqual(page.FramesFingerprint, result.FramesFingerprint);
        Assert.AreEqual(0, Steps);
    }

    [TestMethod]
    public void AnEditOfOneBoneKeepsTheOthers_AndTheUndoPutsTheMoveableBack()
    {
        var before = Moveable;
        string dump = Dump();
        var page = GetFrames(Walk);

        var result = Edit(WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(
            s_lara,
            Walk,
            [new KeyFrameValues(4, new KeyFrameOffset(1.5f, 2, 3), new KeyFrameBox(-1, 2, 30, -4, -5, 6), [new BoneRotation(1, -90, 45.25f, 400)])],
            page.Fingerprint,
            page.FramesFingerprint));

        var edited = Moveable.Animations[Walk].KeyFrames[4];

        Assert.IsTrue(result.Changed);
        Assert.AreEqual(1, Steps);
        Assert.AreEqual(new Vector3(1.5f, 2, 3), edited.Offset);
        Assert.AreEqual(new BoundingBox(new Vector3(-1, 30, -5), new Vector3(2, -4, 6)), edited.BoundingBox);
        Assert.AreEqual(new Vector3(270, 45.25f, 40), edited.Angles[1].Rotations);
        Assert.AreEqual(before.Animations[Walk].KeyFrames[4].Angles[2], edited.Angles[2]);
        Assert.AreSame(before.Animations[Walk].KeyFrames[3], Moveable.Animations[Walk].KeyFrames[3]);

        // The fingerprint of the read is of the old key frames now.
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, [new KeyFrameValues(0)], FramesFingerprint: page.FramesFingerprint));

        Undo();

        Assert.AreSame(before, Moveable);
        Assert.AreEqual(dump, Dump());
    }

    [TestMethod]
    public void ValuesThatAWadCannotStoreAreRefused()
    {
        KeyFrameValues[] refused =
        [
            new(null),
            new(6),
            new(-1),
            new(0, new KeyFrameOffset(40000, 0, 0)),
            new(0, BoundingBox: new KeyFrameBox(5, -5, 1, 0, 0, 1)),
            new(0, BoundingBox: new KeyFrameBox(-5, 5, 0, 1, 0, 1)),
            new(0, Rotations: [new BoneRotation(4, 0, 0, 0)]),
            new(0, Rotations: [new BoneRotation(1, 0, 0, 0), new BoneRotation(1, 5, 0, 0)])
        ];

        foreach (var values in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, [values]));

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, []));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, [new KeyFrameValues(1), new KeyFrameValues(1)]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, 9, [new KeyFrameValues(1)]));
        Assert.AreEqual(0, Steps);
    }

    [TestMethod]
    public void AnAnswerIsAPageOfKeyFrames_WithAtMostAThousandRotations()
    {
        var page = GetFrames(Walk, offset: 1, limit: 2, bones: [2, 0, 2]);

        Assert.AreEqual((6, 1, 3), (page.Total, page.Offset, page.Remaining));
        CollectionAssert.AreEqual(new int?[] { 1, 2 }, page.Frames.Select(static frame => frame.Frame).ToArray());
        CollectionAssert.AreEqual(new[] { 2, 0 }, page.Frames[0].Rotations!.Select(static rotation => rotation.Bone).ToArray());

        Assert.AreEqual(0, GetFrames(Walk, bones: []).Frames[0].Rotations!.Count);
        Assert.AreEqual((0, 0), (GetFrames(Walk, offset: 9).Frames.Count, GetFrames(Walk, offset: 9).Remaining));

        var many = new WadMoveable(new WadMoveableId(60));

        for (int i = 0; i < 30; i++)
            many.Bones.Add(new WadBone { Name = "Bone " + i, Mesh = Moveable.Bones[0].Mesh, OpCode = WadLinkOpcode.NotUseStack });

        many.Animations.Add(WadFixture.Animation("Long", 1, 0, keyFrames: 90, boneCount: 30, nextAnimation: 0, nextFrame: 0));
        _scope.Wads.Destination.Moveables.Add(many.Id, many);

        var capped = Get<KeyFramePage>(WadToolCommandIds.AnimationGetFrames, new GetKeyFramesArguments(new WadObjectIdArgument(WadObjectIdArgument.Moveable, 60), 0, Limit: 100));

        Assert.AreEqual((33, 57), (capped.Frames.Count, capped.Remaining));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationGetFrames, new GetKeyFramesArguments(s_lara, Walk, Limit: 101));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationGetFrames, new GetKeyFramesArguments(s_lara, Walk, Offset: -1));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationGetFrames, new GetKeyFramesArguments(s_lara, Walk, Bones: [4]));
    }

    [TestMethod]
    public void InsertedKeyFramesMoveTheCommandsTheStateChangesAndTheLinksOfOtherAnimations()
    {
        var other = Moveable.Animations[Jump];
        other.NextAnimation = Walk;
        other.NextFrame = 4;

        var result = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, At: 3, Count: 2));
        var walk = Moveable.Animations[Walk];

        Assert.AreEqual((8, 7), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(1, Steps, "The insertion and what follows it are one step.");
        Assert.AreEqual(walk.KeyFrames[2].Offset, walk.KeyFrames[4].Offset);
        Assert.AreEqual((10, 5, 2, 0), (walk.AnimCommands[0].Parameter1, walk.AnimCommands[1].Parameter1, walk.AnimCommands[2].Parameter1, walk.AnimCommands[3].Parameter1));
        CollectionAssert.AreEqual(new[] { (1, 5), (6, 7), (0, 2) }, Ranges(walk));
        Assert.AreEqual(6, Moveable.Animations[Jump].NextFrame);
        Assert.AreEqual(4, other.NextFrame, "The animation of the old moveable stays, for the undo.");
        Assert.AreEqual(0, Moveable.Animations[Stand].NextFrame, "A link to the start stays at the start.");

        Undo();

        Assert.AreSame(other, Moveable.Animations[Jump]);
    }

    [TestMethod]
    public void KeyFramesAreInsertedWithValuesOrCopiedFromAnotherAnimation()
    {
        _ = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Frames: [new KeyFrameValues(Rotations: [new BoneRotation(2, 1, 2, 3)])]));

        var walk = Moveable.Animations[Walk];

        Assert.AreEqual(new Vector3(1, 2, 3), walk.KeyFrames[6].Angles[2].Rotations);
        Assert.AreEqual(walk.KeyFrames[5].Angles[1], walk.KeyFrames[6].Angles[1], "The rest comes from the key frame before the place.");

        _ = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Jump, At: 0, CopyFrom: new KeyFrameSourceArgument(s_lara, Walk, 5)));

        Assert.AreEqual(5, Moveable.Animations[Jump].KeyFrames.Count);
        Assert.AreEqual(walk.KeyFrames[5].Offset, Moveable.Animations[Jump].KeyFrames[0].Offset);
        Assert.AreEqual(7, Moveable.Animations[Walk].NextFrame, "Frame 1 of Jump moved by two key frames of three game frames.");

        var twoBones = new KeyFrameSourceArgument(new WadObjectIdArgument(WadObjectIdArgument.Moveable, 37), 0);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, CopyFrom: twoBones));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Count: 1, Frames: [new KeyFrameValues()]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Count: 0));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, At: 8, Count: 1));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Count: int.MaxValue));
        Assert.AreEqual(2, Steps);
    }

    [TestMethod]
    public void AddedKeyFramesArePlayed_AndAnAnimationThatEndsEarlierIsAWarning()
    {
        // Stand has four key frames at rate 2, so its last one is at game frame 6.
        Moveable.Animations[Stand].EndFrame = 5;

        var result = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Stand, Count: 5));

        Assert.AreEqual((9, 15), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(0, result.Warnings.Count);

        result = Edit(WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Stand, First: 8, Last: 0, Count: 4));

        Assert.AreEqual((13, 23), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(0, result.Warnings.Count);

        // Walk has six key frames at rate 1, so an end one game frame early is the key frame before the last one.
        Moveable.Animations[Walk].EndFrame = 4;
        result = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Count: 3));

        Assert.AreEqual((9, 7), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(0, result.Warnings.Count);

        Undo();

        Moveable.Animations[Walk].EndFrame = 3;
        result = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, Count: 1));

        Assert.AreEqual(3, result.Animation.EndFrame);
        StringAssert.Contains(result.Warnings.Single(), "ends at game frame 3");

        result = Edit(WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Walk, First: 6, Last: 0, Count: 2));

        StringAssert.Contains(result.Warnings.Single(), "game frame 8");

        result = Edit(WadToolCommandIds.AnimationInsertFrames, new InsertKeyFramesArguments(s_lara, Walk, At: 1, Count: 2));

        Assert.AreEqual(5, result.Animation.EndFrame);
        Assert.AreEqual(0, result.Warnings.Count, "The new key frames are before the end.");
    }

    [TestMethod]
    public void DeletedKeyFramesAreReportedWhereAStateChangeLostThemAll_AndOneAlwaysStays()
    {
        var result = Edit(WadToolCommandIds.AnimationDeleteFrames, new DeleteKeyFramesArguments(s_lara, Walk, First: 4, Last: 5));
        var walk = Moveable.Animations[Walk];

        Assert.AreEqual((4, 3), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(1, result.Warnings.Count);
        CollectionAssert.AreEqual(new[] { (1, 3), (3, 3), (0, 2) }, Ranges(walk));

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationDeleteFrames, new DeleteKeyFramesArguments(s_lara, Walk, First: 0, Last: 3));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationDeleteFrames, new DeleteKeyFramesArguments(s_lara, Walk));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationDeleteFrames, new DeleteKeyFramesArguments(s_lara, Walk, EveryNth: 1));

        result = Edit(WadToolCommandIds.AnimationDeleteFrames, new DeleteKeyFramesArguments(s_lara, Walk, EveryNth: 2));

        Assert.AreEqual((2, 1), (result.Animation.KeyFrames, result.Animation.EndFrame));
        Assert.AreEqual(2, Steps);
    }

    [TestMethod]
    public void BlendedKeyFramesKeepTheMovement_AndCloseALoop()
    {
        var result = Edit(WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Walk, First: 5, Last: 0, Count: 2));

        Assert.AreEqual((8, 7), (result.Animation.KeyFrames, result.Animation.EndFrame));

        result = Edit(WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Stand, AnimationResampling.EveryGameFrame));

        Assert.AreEqual((7, 1, 6), (result.Animation.KeyFrames, result.Animation.FrameRate, result.Animation.EndFrame));
        Assert.AreEqual(new Vector3(4, -2, 1), Moveable.Animations[Stand].KeyFrames[1].Offset);

        result = Edit(WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Jump, AnimationResampling.Stretch, 2));

        Assert.AreEqual((5, 3, 12), (result.Animation.KeyFrames, result.Animation.FrameRate, result.Animation.EndFrame));
        Assert.AreEqual(2, Moveable.Animations[Walk].NextFrame);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Walk, First: 3, Last: 1, Count: 2));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Walk, First: 1, Last: 1, Count: 2));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationInterpolateFrames, new InterpolateKeyFramesArguments(s_lara, Walk, First: 1, Last: 2, Count: 40000));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Walk, AnimationResampling.Stretch));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Walk, AnimationResampling.EveryGameFrame, 2));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Walk, AnimationResampling.Stretch, int.MaxValue));
        Assert.AreEqual(3, Steps);

        // Walk plays a key frame per game frame already.
        Assert.IsFalse(Edit(WadToolCommandIds.AnimationResample, new ResampleAnimationArguments(s_lara, Walk, AnimationResampling.EveryGameFrame)).Changed);
        Assert.AreEqual(3, Steps);
    }

    [TestMethod]
    public void AReversalTurnsTheCommandsAndTheStateChangesAround_AndTwoGiveTheAnimationBack()
    {
        string before = Dump();

        _ = Edit(WadToolCommandIds.AnimationReverse, new KeyFrameRangeArguments(s_lara, Walk));

        var walk = Moveable.Animations[Walk];

        Assert.AreEqual((2, 3), (walk.AnimCommands[1].Parameter1, walk.AnimCommands[2].Parameter1));
        CollectionAssert.AreEqual(new[] { (2, 4), (0, 1), (3, 5) }, Ranges(walk));
        Assert.AreEqual(1, walk.NextFrame);

        _ = Edit(WadToolCommandIds.AnimationReverse, new KeyFrameRangeArguments(s_lara, Walk));

        Assert.AreEqual(before, Dump());
    }

    [TestMethod]
    public void AMirrorSwapsTheArms_AndTwoGiveTheKeyFramesBack()
    {
        // The root of the fixture turns by about 90 degrees, so its arms lie along the depth axis and do not pair across it.
        Assert.IsTrue(Edit(WadToolCommandIds.AnimationMirror, new KeyFrameRangeArguments(s_lara, Walk)).Warnings.Single().Contains("quarter turn", StringComparison.Ordinal));
        Undo();

        KeyFrameValues[] facingForward = [.. Enumerable.Range(0, 6).Select(static keyFrame => new KeyFrameValues(keyFrame, Rotations: [new BoneRotation(0, 0, 0, 0)]))];
        _ = Edit(WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, facingForward));

        var before = Moveable.Animations[Walk];
        string dump = Dump();
        var result = Edit(WadToolCommandIds.AnimationMirror, new KeyFrameRangeArguments(s_lara, Walk, 1, 3));
        var after = Moveable.Animations[Walk];
        var old = before.KeyFrames[2];
        var mirrored = after.KeyFrames[2];

        Assert.AreEqual(new Vector3(-old.Offset.X, old.Offset.Y, old.Offset.Z), mirrored.Offset);
        Assert.AreEqual(old.Angles[3].Rotations.X, mirrored.Angles[2].Rotations.X, "The left arm has the pitch of the right one.");
        Assert.AreEqual(360.0f - old.Angles[3].Rotations.Y, mirrored.Angles[2].Rotations.Y);
        Assert.AreSame(before.KeyFrames[4], after.KeyFrames[4], "The key frames out of the range stay.");
        Assert.AreEqual(1, result.Warnings.Count, "Only the bones of Lara are known to pair.");

        _ = Edit(WadToolCommandIds.AnimationMirror, new KeyFrameRangeArguments(s_lara, Walk, 1, 3));

        Assert.AreEqual(dump, Dump());
    }

    [TestMethod]
    public void TheTwoPartsOfASplitPlayAsTheAnimationDid()
    {
        var other = Moveable.Animations[Jump];
        other.NextAnimation = Walk;
        other.NextFrame = 4;

        var result = Get<SplitAnimationResult>(WadToolCommandIds.AnimationSplit, new SplitAnimationArguments(s_lara, Walk, 3));

        Assert.AreEqual((4, 3, 3, 1), (result.First.KeyFrames, result.First.EndFrame, result.First.NextAnimation, result.First.NextFrame));
        Assert.AreEqual((3, 2, 2, 1), (result.Second.KeyFrames, result.Second.EndFrame, result.Second.NextAnimation, result.Second.NextFrame));
        Assert.AreEqual((3, "Walk - splitted", 4), (result.Second.Index, result.Second.Name, result.Count));
        Assert.AreEqual(result.First.EndVelocity, result.Second.StartVelocity);
        Assert.AreEqual((2, 2), (result.First.Commands, result.Second.Commands));
        Assert.AreEqual((3, 1), (Moveable.Animations[Jump].NextAnimation, Moveable.Animations[Jump].NextFrame), "A link past the split leads to the second part.");
        Assert.AreEqual(1, Steps);

        foreach (int keyFrame in new[] { 0, 3, 7 })
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSplit, new SplitAnimationArguments(s_lara, Walk, keyFrame));

        Undo();

        var unlinked = Get<SplitAnimationResult>(WadToolCommandIds.AnimationSplit, new SplitAnimationArguments(s_lara, Walk, 3, "End", Link: false));

        Assert.AreEqual((2, 1, "End"), (unlinked.First.NextAnimation, unlinked.First.NextFrame, unlinked.Second.Name));
    }

    [TestMethod]
    public void BrokenLinksAreRepaired_AndNamesOnlyWhenAsked()
    {
        Moveable.Animations[Jump].EndFrame = 50;
        Moveable.Animations[Jump].NextAnimation = 7;

        var result = Get<FixAnimationsResult>(WadToolCommandIds.AnimationFix, new FixAnimationsArguments(s_lara));

        CollectionAssert.AreEqual(new[] { Jump }, result.Changed.ToArray());
        Assert.AreEqual((6, 1, "Jump"), (Moveable.Animations[Jump].EndFrame, Moveable.Animations[Jump].NextAnimation, Moveable.Animations[Jump].Name));
        Assert.AreEqual(1, Steps);
        Assert.AreEqual(0, Get<FixAnimationsResult>(WadToolCommandIds.AnimationFix, new FixAnimationsArguments(s_lara)).Changed.Count);
        Assert.AreEqual(1, Steps);

        CollectionAssert.AreEqual(
            new[] { Stand },
            Get<FixAnimationsResult>(WadToolCommandIds.AnimationFix, new FixAnimationsArguments(s_lara, [Stand], [WadAnimationFix.Name])).Changed.ToArray());
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationFix, new FixAnimationsArguments(s_lara, [3]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationFix, new FixAnimationsArguments(s_lara, Fixes: []));
    }

    [TestMethod]
    public void BoundingBoxesEncloseTheChosenMeshes_AndGrowAndClear()
    {
        // In the rest pose the box of the root mesh alone is the box of its vertices.
        _ = Edit(WadToolCommandIds.AnimationSetFrames, new SetKeyFramesArguments(s_lara, Walk, [new KeyFrameValues(0, new KeyFrameOffset(100, 0, 0), Rotations: [new BoneRotation(0, 0, 0, 0)])]));

        var root = SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Calculate, Walk, 0, 0, Bones: [0]));
        var vertices = Moveable.Bones[0].Mesh.VertexPositions;
        var box = Moveable.Animations[Walk].KeyFrames[0].BoundingBox;

        Assert.IsTrue(root.Changed);
        Assert.AreEqual(1, root.Animations);
        Assert.AreEqual((int)(vertices.Min(static position => position.X) + 100), (int)box.Minimum.X);
        Assert.AreEqual((int)vertices.Max(static position => position.Y), (int)box.Minimum.Y, "The minimum holds the top.");
        Assert.AreEqual((int)vertices.Min(static position => position.Y), (int)box.Maximum.Y);

        // Every animation in one step.
        int steps = Steps;
        var all = SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Calculate));

        Assert.AreEqual((3, steps + 1), (all.Animations, Steps));
        Assert.IsNull(all.FramesFingerprint);
        Assert.IsFalse(SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Calculate)).Changed);

        var before = GetFrames(Walk).Frames[0].BoundingBox!;

        _ = SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Grow, Walk, GrowBy: new KeyFrameOffset(1, 2, 3)));

        Assert.AreEqual(
            new KeyFrameBox(before.MinX - 1, before.MaxX + 1, before.Top + 2, before.Bottom - 2, before.MinZ - 3, before.MaxZ + 3),
            GetFrames(Walk).Frames[0].BoundingBox);

        var given = new KeyFrameBox(-10, 10, 50, 0, -10, 10);

        Assert.AreEqual(given, SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Set, Walk, Box: given)).Enclosing);
        Assert.AreEqual(new KeyFrameBox(0, 0, 0, 0, 0, 0), SetBoxes(new SetBoundingBoxesArguments(s_lara, BoundingBoxAction.Clear, Walk)).Enclosing);

        SetBoundingBoxesArguments[] refused =
        [
            new(s_lara, BoundingBoxAction.Set, Walk),
            new(s_lara, BoundingBoxAction.Clear, Walk, Box: given),
            new(s_lara, BoundingBoxAction.Grow, Walk),
            new(s_lara, BoundingBoxAction.Calculate, Walk, Bones: []),
            new(s_lara, BoundingBoxAction.Calculate, Walk, Bones: [4]),
            new(s_lara, BoundingBoxAction.Set, Walk, Box: given with { Top = -1 }),
            new(s_lara, BoundingBoxAction.Calculate, First: 1)
        ];

        foreach (var arguments in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationSetBoundingBoxes, arguments);
    }

    [TestMethod]
    public void ExportedAnimationsComeBackAsOneStep_AndAFileInTheWayStopsTheExport()
    {
        string folder = Directory.CreateTempSubdirectory("WadAnimationCommandTests").FullName;

        try
        {
            Moveable.Animations[Stand].Name = "Stand: a/b";

            string before = Dump();
            var exported = Get<ExportAnimationsResult>(WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, Folder: folder));

            CollectionAssert.AreEqual(new[] { "0000_Stand_ a_b.anim", "0001_Walk.anim", "0002_Jump.anim" }, exported.Files.Select(static file => Path.GetFileName(file.File)).ToArray());
            Assert.AreEqual(0, Steps);

            File.Delete(exported.Files[0].File);
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, Folder: folder));
            Assert.IsFalse(File.Exists(exported.Files[0].File), "Nothing is written when one file is in the way.");
            _ = Get<ExportAnimationsResult>(WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, Folder: folder, Overwrite: true));

            // Other animations take their place, a file is no animation, and one is past the list.
            _ = Edit(WadToolCommandIds.AnimationReverse, new KeyFrameRangeArguments(s_lara, Walk));
            File.WriteAllText(Path.Combine(folder, "0002_Zero.anim"), "no animation");
            File.WriteAllText(Path.Combine(folder, "notes.anim"), "no number");
            File.Copy(exported.Files[2].File, Path.Combine(folder, "0005_Extra.anim"));

            int steps = Steps;
            var imported = Get<ImportAnimationBatchResult>(WadToolCommandIds.AnimationImportBatch, new ImportAnimationBatchArguments(s_lara, folder));

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, imported.Imported.Select(static file => file.Index).ToArray());
            CollectionAssert.AreEqual(new[] { "0002_Zero.anim", "0005_Extra.anim" }, imported.Skipped.Select(static file => Path.GetFileName(file.File)).ToArray());
            Assert.AreEqual((0, 3, steps + 1), (imported.Filled, imported.Count, Steps));
            Assert.AreEqual(before, Dump());

            imported = Get<ImportAnimationBatchResult>(WadToolCommandIds.AnimationImportBatch, new ImportAnimationBatchArguments(s_lara, folder, FillMissing: true));

            Assert.AreEqual((2, 6), (imported.Filled, imported.Count));
            Assert.AreEqual(("Jump", 1), (Moveable.Animations[5].Name, Moveable.Animations[4].KeyFrames.Count));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void OneAnimationIsExportedToAPath()
    {
        string folder = Directory.CreateTempSubdirectory("WadAnimationCommandTests").FullName;
        string path = Path.Combine(folder, "walk.anim");

        try
        {
            _ = Get<ExportAnimationsResult>(WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, [Walk], path));

            Assert.IsTrue(File.Exists(path));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, [Walk], path));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, Path: path, Overwrite: true));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, [Walk], path, folder, Overwrite: true));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationExport, new ExportAnimationsArguments(s_lara, [Walk], Path.Combine(folder, "walk.txt")));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.AnimationImportBatch, new ImportAnimationBatchArguments(s_lara, folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private WadMoveable Moveable => _scope.Wads.Destination.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];

    private WadHistory History => WadHistory.Of(_scope.Workspace.Destination ?? throw new AssertFailedException("The scope has no destination."));

    private int Steps => History.History.UndoDescriptions.Count;

    private string Dump()
        => WadTextDump.Dump(_scope.Wads.Destination);

    private void Undo()
        => Assert.IsTrue(History.History.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome is Nickelony.Toolkit.Undo.UndoOutcome.Applied);

    private static (int, int)[] Ranges(WadAnimation animation)
        => [.. animation.StateChanges.SelectMany(static change => change.Dispatches).Select(static dispatch => ((int)dispatch.InFrame, (int)dispatch.OutFrame))];

    private KeyFramePage GetFrames(int index, int offset = 0, int limit = 10, IReadOnlyList<int>? bones = null)
        => Get<KeyFramePage>(WadToolCommandIds.AnimationGetFrames, new GetKeyFramesArguments(s_lara, index, Offset: offset, Limit: limit, Bones: bones));

    private KeyFrameEditResult Edit(string id, object arguments)
        => Get<KeyFrameEditResult>(id, arguments);

    private SetBoundingBoxesResult SetBoxes(SetBoundingBoxesArguments arguments)
        => Get<SetBoundingBoxesResult>(WadToolCommandIds.AnimationSetBoundingBoxes, arguments);

    // The declared type of the arguments is object, which JSON writes by the type of the value.
    private TResult Get<TResult>(string id, object arguments)
        where TResult : class
    {
        var result = Run(id, arguments);

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

        return result.ReadValue<TResult>() ?? throw new AssertFailedException(id + " answered nothing.");
    }

    private void AssertFails(CommandRunOutcome outcome, string id, object arguments)
    {
        string before = Dump();
        var result = Run(id, arguments);

        Assert.AreEqual(outcome, result.Outcome, id + ": " + result.Message);
        Assert.AreEqual(before, Dump(), "A refusal changes nothing.");
    }

    // The arguments and the answer go through JSON, as those of an agent do.
    private CommandRunResult Run(string id, object arguments)
        => _host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}
