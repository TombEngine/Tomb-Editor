using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace TombLib.Data.Tests.Wad.AnimationEditing;

/// <summary>
/// The edits of the key frames of an animation: the key frames that they make and keep, the end frame and the frame rate that go with them, and where they say that the game frames went.
/// </summary>
[TestClass]
public sealed class KeyFrameEditsTests
{
    [TestMethod]
    public void InsertedKeyFramesPushTheLaterOnesBack_AndTheAnimationStillPlaysToItsEnd()
    {
        var animation = Animation(keyFrames: 3, frameRate: 2);
        var original = animation.KeyFrames.ToList();
        var inserted = KeyFrameEdits.CreateRestPose(2);

        var map = KeyFrameEdits.Insert(animation, 1, [inserted]);

        CollectionAssert.AreEqual(new[] { original[0], inserted, original[1], original[2] }, animation.KeyFrames);
        Assert.AreEqual(6, animation.EndFrame);
        AssertMoves(map, [0, 2, 4, 5, 6]);
        Assert.AreEqual(2, inserted.Angles.Count);
    }

    [TestMethod]
    public void AppendedKeyFramesMoveNoFrame_ButTheEndFrameFollows()
    {
        var animation = Animation(keyFrames: 2, frameRate: 3);

        var map = KeyFrameEdits.Insert(animation, 2, [KeyFrameEdits.CreateRestPose(2)]);

        Assert.AreEqual(6, animation.EndFrame);
        AssertMoves(map, [0, 1, 2, 3]);
    }

    [TestMethod]
    public void AnAnimationThatEndsBeforeItsLastFrame_StillEndsAtTheSamePose()
    {
        var animation = Animation(keyFrames: 5, frameRate: 1);
        animation.EndFrame = 2;

        _ = KeyFrameEdits.Insert(animation, 1, [KeyFrameEdits.CreateRestPose(2)]);
        Assert.AreEqual(3, animation.EndFrame);

        _ = KeyFrameEdits.Insert(animation, 6, [KeyFrameEdits.CreateRestPose(2)]);
        Assert.AreEqual(3, animation.EndFrame);

        _ = KeyFrameEdits.Delete(animation, 2, 3);
        Assert.AreEqual(1, animation.EndFrame, "The frame before the deleted ones.");
    }

    [TestMethod]
    public void AnAnimationThatEndsJustBeforeItsLastKeyFrame_StillPlaysIntoTheLastOne()
    {
        // Eight key frames at rate 2 end at game frame 14; many animations stop one before it, so that a loop does not show a pose twice.
        AssertEnd(23, static animation => KeyFrameEdits.Insert(animation, 8, RestPoses(5)));
        AssertEnd(23, static animation => KeyFrameEdits.Insert(animation, 3, RestPoses(5)));
        AssertEnd(21, static animation => KeyFrameEdits.Interpolate(animation, 7, 0, 4));
        AssertEnd(27, static animation => KeyFrameEdits.Resample(animation, 2));
        AssertEnd(13, static animation => KeyFrameEdits.ResampleToGameFrames(animation));
        AssertEnd(9, static animation => KeyFrameEdits.Delete(animation, 2, 3));
        AssertEnd(12, static animation => KeyFrameEdits.Delete(animation, 7, 7));
        AssertEnd(6, static animation => KeyFrameEdits.DeleteEveryNth(animation, 2));

        static void AssertEnd(int expected, Func<WadAnimation, GameFrameMap> edit)
        {
            var animation = Animation(keyFrames: 8, frameRate: 2);
            animation.EndFrame = 13;

            _ = edit(animation);

            Assert.AreEqual(expected, animation.EndFrame);
        }
    }

    [TestMethod]
    public void AtFrameRateOne_AnAnimationThatEndsOneKeyFrameBeforeTheLast_PlaysToItsEndToo()
    {
        // Eight key frames at rate 1 end at game frame 7.
        AssertEnd(9, static animation => KeyFrameEdits.Insert(animation, 8, RestPoses(3)));
        AssertEnd(9, static animation => KeyFrameEdits.Insert(animation, 7, RestPoses(3)));
        AssertEnd(9, static animation => KeyFrameEdits.Insert(animation, 2, RestPoses(3)));
        AssertEnd(9, static animation => KeyFrameEdits.Replace(animation, 6, 7, RestPoses(5)));
        AssertEnd(6, static animation => KeyFrameEdits.Replace(animation, 6, 7, RestPoses(2)));
        AssertEnd(10, static animation => KeyFrameEdits.Interpolate(animation, 7, 0, 4));
        AssertEnd(9, static animation => KeyFrameEdits.Interpolate(animation, 6, 7, 3));
        AssertEnd(13, static animation => KeyFrameEdits.Resample(animation, 2));
        AssertEnd(4, static animation => KeyFrameEdits.Delete(animation, 2, 3));
        AssertEnd(6, static animation => KeyFrameEdits.Delete(animation, 7, 7));

        static void AssertEnd(int expected, Func<WadAnimation, GameFrameMap> edit)
        {
            var animation = Animation(keyFrames: 8, frameRate: 1);
            animation.EndFrame = 6;

            _ = edit(animation);

            Assert.AreEqual(expected, animation.EndFrame);
            Assert.IsTrue(KeyFrameEdits.PlaysToEnd(animation));
        }
    }

    [TestMethod]
    public void KeyFramesAddedAfterAResampleToGameFrames_ArePlayed()
    {
        var animation = Animation(keyFrames: 8, frameRate: 2);
        animation.EndFrame = 13;

        _ = KeyFrameEdits.ResampleToGameFrames(animation);
        _ = KeyFrameEdits.Insert(animation, 15, RestPoses(3));

        Assert.AreEqual((18, 16), (animation.KeyFrames.Count, animation.EndFrame));
    }

    [TestMethod]
    public void ReplacedKeyFramesGiveTheirFramesToTheNewOnes_AndTheEndStaysWhereItWas()
    {
        var animation = Animation(keyFrames: 8, frameRate: 2);
        var original = animation.KeyFrames.ToList();
        var pasted = RestPoses(2);
        animation.EndFrame = 13;

        var map = KeyFrameEdits.Replace(animation, 6, 7, pasted);

        CollectionAssert.AreEqual(original.Take(6).Concat(pasted).ToList(), animation.KeyFrames);
        Assert.AreEqual(13, animation.EndFrame, "As many key frames as before change no frame.");
        AssertMoves(map, [.. Enumerable.Range(0, 15)]);

        map = KeyFrameEdits.Replace(animation, 2, 3, RestPoses(4));

        Assert.AreEqual(10, animation.KeyFrames.Count);
        Assert.AreEqual(17, animation.EndFrame);
        Assert.AreEqual((2, 4, 8, 12), (map.Move(2), map.Move(4), map.Move(6), map.Move(8)));

        _ = KeyFrameEdits.Replace(animation, 0, 9, RestPoses(3));

        Assert.AreEqual((3, 4), (animation.KeyFrames.Count, animation.EndFrame));
    }

    [TestMethod]
    public void DeletedKeyFramesGoToTheKeyFrameThatTakesTheirPlace()
    {
        var animation = Animation(keyFrames: 5, frameRate: 1);
        var original = animation.KeyFrames.ToList();

        var map = KeyFrameEdits.Delete(animation, 1, 2);

        CollectionAssert.AreEqual(new[] { original[0], original[3], original[4] }, animation.KeyFrames);
        Assert.AreEqual(2, animation.EndFrame);
        AssertMoves(map, [0, 1, 1, 1, 2]);
        Assert.AreEqual(0, map.MoveLast(2));
        Assert.IsTrue(map.IsDeleted(1, 2));
        Assert.IsFalse(map.IsDeleted(0, 2));
        Assert.IsFalse(map.IsDeleted(2, 3));
    }

    [TestMethod]
    public void KeyFramesDeletedFromTheEnd_MoveTheLastFramesToTheNewLastFrame()
    {
        var animation = Animation(keyFrames: 4, frameRate: 2);

        var map = KeyFrameEdits.Delete(animation, 2, 3);

        Assert.AreEqual(2, animation.EndFrame);
        Assert.AreEqual(2, map.Move(6));
        Assert.AreEqual(3, map.Move(7), "A frame past the last one keeps its distance to it.");
    }

    [TestMethod]
    public void DeletingEveryKeyFrame_LeavesAnEmptyAnimation()
    {
        var animation = Animation(keyFrames: 2, frameRate: 2);

        var map = KeyFrameEdits.Delete(animation, 0, 1);

        Assert.AreEqual(0, animation.KeyFrames.Count);
        Assert.AreEqual(0, animation.EndFrame);
        Assert.AreEqual(0, map.Move(2));
    }

    [TestMethod]
    public void ThinningRemovesTheLastKeyFrameAndEveryNthBeforeIt_AndTheFramesCloseUp()
    {
        var animation = Animation(keyFrames: 5, frameRate: 2);
        var original = animation.KeyFrames.ToList();

        var map = KeyFrameEdits.DeleteEveryNth(animation, 2);

        CollectionAssert.AreEqual(new[] { original[1], original[3] }, animation.KeyFrames);
        Assert.AreEqual(2, animation.EndFrame);
        Assert.AreEqual(0, map.Move(0));
        Assert.AreEqual(0, map.Move(2));
        Assert.AreEqual(1, map.Move(4), "A deleted key frame lies between its neighbours.");
        Assert.AreEqual(2, map.Move(6));
        Assert.AreEqual(2, map.Move(8));
    }

    [TestMethod]
    public void InterpolatedKeyFramesReplaceTheOnesBetween_AndBlendTheRootTheBonesAndTheBoundingBox()
    {
        var animation = Animation(keyFrames: 3, frameRate: 1);
        animation.KeyFrames[0] = KeyFrame(Vector3.Zero, 0.0f, new BoundingBox(Vector3.Zero, Vector3.One));
        animation.KeyFrames[2] = KeyFrame(new Vector3(100, 0, 0), 90.0f, new BoundingBox(Vector3.One, new Vector3(3)));
        var first = animation.KeyFrames[0];
        var last = animation.KeyFrames[2];

        var map = KeyFrameEdits.Interpolate(animation, 0, 2, 3);

        Assert.AreEqual(5, animation.KeyFrames.Count);
        Assert.AreSame(first, animation.KeyFrames[0]);
        Assert.AreSame(last, animation.KeyFrames[4]);
        Assert.AreEqual(new Vector3(50, 0, 0), animation.KeyFrames[2].Offset);
        Assert.AreEqual(new BoundingBox(new Vector3(0.5f), new Vector3(2)), animation.KeyFrames[2].BoundingBox);
        Assert.AreEqual(45.0f, animation.KeyFrames[2].Angles[1].Rotations.Y, 0.01f, "The bone turns half way.");
        Assert.AreEqual(4, animation.EndFrame);
        AssertMoves(map, [0, 2, 4]);
    }

    [TestMethod]
    public void AnInterpolationTurnsABoneTheShortWay()
    {
        var animation = Animation(keyFrames: 2, frameRate: 1);
        animation.KeyFrames[0] = KeyFrame(Vector3.Zero, 350.0f, new BoundingBox());
        animation.KeyFrames[1] = KeyFrame(Vector3.Zero, 30.0f, new BoundingBox());

        _ = KeyFrameEdits.Interpolate(animation, 0, 1, 1);

        Assert.AreEqual(10.0f, animation.KeyFrames[1].Angles[1].Rotations.Y, 0.01f);
    }

    [TestMethod]
    public void AnInterpolationFromTheLastKeyFrameToTheFirst_ClosesTheLoop()
    {
        var animation = Animation(keyFrames: 3, frameRate: 2);
        var original = animation.KeyFrames.ToList();

        var map = KeyFrameEdits.Interpolate(animation, 2, 0, 1);

        CollectionAssert.AreEqual(original, animation.KeyFrames.Take(3).ToList());
        Assert.AreEqual(new Vector3(1, 0, 0), animation.KeyFrames[3].Offset);
        Assert.AreEqual(6, animation.EndFrame);
        AssertMoves(map, [0, 1, 2, 3, 4]);
    }

    [TestMethod]
    public void AnAnimationResampledToGameFrames_KeepsEveryPoseOnItsFrame()
    {
        var animation = Animation(keyFrames: 3, frameRate: 2);

        var map = KeyFrameEdits.ResampleToGameFrames(animation);

        Assert.AreEqual(1, animation.FrameRate);
        Assert.AreEqual(4, animation.EndFrame);
        CollectionAssert.AreEqual(new[] { 0.0f, 0.5f, 1.0f, 1.5f, 2.0f }, animation.KeyFrames.Select(static keyFrame => keyFrame.Offset.X).ToList());
        AssertMoves(map, [0, 1, 2, 3, 4]);
    }

    [TestMethod]
    public void AResampledAnimationIsLonger_AndItsFramesSpread()
    {
        var animation = Animation(keyFrames: 3, frameRate: 2);

        var map = KeyFrameEdits.Resample(animation, 3);

        Assert.AreEqual(7, animation.KeyFrames.Count);
        Assert.AreEqual(2, animation.FrameRate);
        Assert.AreEqual(12, animation.EndFrame);
        AssertMoves(map, [0, 3, 6, 9, 12]);
    }

    [TestMethod]
    public void BlendedKeyFramesKeepTheExactAnglesOfABoneThatDoesNotTurn()
    {
        var animation = Animation(keyFrames: 2, frameRate: 1);
        var angles = new Vector3(12.34f, 89.99f, 271.0001f);

        foreach (var keyFrame in animation.KeyFrames)
            keyFrame.Angles[0] = new WadKeyFrameRotation { Rotations = angles };

        _ = KeyFrameEdits.Resample(animation, 2);

        Assert.AreEqual(angles, animation.KeyFrames[1].Angles[0].Rotations);
    }

    [TestMethod]
    public void AReversedRangeIncludesItsLastKeyFrame_AndItsFramesTurnAround()
    {
        var animation = Animation(keyFrames: 5, frameRate: 2);
        var original = animation.KeyFrames.ToList();

        var map = KeyFrameEdits.Reverse(animation, 1, 3);

        CollectionAssert.AreEqual(new[] { original[0], original[3], original[2], original[1], original[4] }, animation.KeyFrames);
        Assert.AreEqual(8, animation.EndFrame);
        AssertMoves(map, [0, 1, 6, 5, 4, 3, 2, 7, 8]);
    }

    [TestMethod]
    public void AMirrorSwapsTheTurnsOfPairedBones_TurnsALoneBoneTheOtherWay_AndFlipsTheWidth()
    {
        var animation = new WadAnimation();
        var original = KeyFrameEdits.Create(
            new Vector3(10, 2, 3),
            new BoundingBox(new Vector3(-10, 0, 0), new Vector3(20, 5, 5)),
            [Rotation(5, 30, 0), Rotation(0, 40, 10), Rotation(0, 60, 0)]);
        animation.KeyFrames.Add(original);

        KeyFrameEdits.Mirror(animation, [[0, -1], [1, 2]], 0, 0);

        var mirrored = animation.KeyFrames[0];
        Assert.AreEqual(new Vector3(-10, 2, 3), mirrored.Offset);
        Assert.AreEqual(new BoundingBox(new Vector3(-20, 0, 0), new Vector3(10, 5, 5)), mirrored.BoundingBox, "The box keeps its smaller width at the minimum.");
        CollectionAssert.AreEqual(
            new[] { new Vector3(5, 330, 0), new Vector3(0, 300, 0), new Vector3(0, 320, 350) },
            mirrored.Angles.Select(static angle => angle.Rotations).ToList());

        KeyFrameEdits.Mirror(animation, [[0, -1], [1, 2]], 0, 0);

        Assert.AreEqual(original.BoundingBox, animation.KeyFrames[0].BoundingBox, "Two mirrors give the key frame back.");
        CollectionAssert.AreEqual(original.Angles, animation.KeyFrames[0].Angles);
        Assert.AreEqual(new Vector3(10, 2, 3), original.Offset, "The original key frame stays.");
    }

    [TestMethod]
    public void AMirrorFlipsTheDepthWhenMostKeyFramesAreTurnedAQuarter()
    {
        var straight = KeyFrameEdits.CreateRestPose(1);
        var turned = KeyFrameEdits.Create(Vector3.Zero, new BoundingBox(), [Rotation(0, 90, 0)]);

        Assert.IsFalse(KeyFrameEdits.MirrorFlipsDepth([straight, turned]));
        Assert.IsTrue(KeyFrameEdits.MirrorFlipsDepth([straight, turned, turned]));
    }

    // An animation of two bones whose root moves one unit per key frame, and which plays all of its frames.
    internal static WadAnimation Animation(int keyFrames, byte frameRate)
    {
        var animation = new WadAnimation { FrameRate = frameRate, EndFrame = (ushort)((keyFrames - 1) * frameRate) };

        animation.KeyFrames.AddRange(Enumerable.Range(0, keyFrames).Select(static index => KeyFrame(new Vector3(index, 0, 0), 0.0f, new BoundingBox())));

        return animation;
    }

    private static WadKeyFrame[] RestPoses(int count)
        => [.. Enumerable.Range(0, count).Select(static _ => KeyFrameEdits.CreateRestPose(2))];

    private static WadKeyFrame KeyFrame(Vector3 offset, float yaw, BoundingBox box)
        => KeyFrameEdits.Create(offset, box, [Rotation(0, 0, 0), Rotation(0, yaw, 0)]);

    private static WadKeyFrameRotation Rotation(float x, float y, float z)
        => new() { Rotations = new Vector3(x, y, z) };

    private static void AssertMoves(GameFrameMap map, IReadOnlyList<int> expected)
        => CollectionAssert.AreEqual(expected.ToList(), Enumerable.Range(0, map.OldLast + 1).Select(map.Move).ToList());
}
