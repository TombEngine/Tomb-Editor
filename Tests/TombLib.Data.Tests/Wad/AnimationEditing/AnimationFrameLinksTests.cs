using System.Linq;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace TombLib.Data.Tests.Wad.AnimationEditing;

/// <summary>What names a frame of an animation follows the edits of its key frames: its commands, the ranges of its state changes and the links that lead to it.</summary>
[TestClass]
public sealed class AnimationFrameLinksTests
{
    [TestMethod]
    public void FrameBasedCommandsFollowTheirPoses_AndTheOthersStay()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 4, frameRate: 2);
        var sound = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 2 };
        var past = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 9 };
        var position = new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter1 = 2 };
        animation.AnimCommands.AddRange([sound, past, position]);

        AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Reverse(animation, 0, 3));

        Assert.AreEqual(4, sound.Parameter1);
        Assert.AreEqual(9, past.Parameter1, "A command past the last frame never runs.");
        Assert.AreEqual(2, position.Parameter1, "The position command names no frame.");

        AnimationFrameLinks.MoveCommands(animation, KeyFrameEdits.Delete(animation, 0, 1));

        Assert.AreEqual(0, sound.Parameter1);
        Assert.AreEqual(5, past.Parameter1);
    }

    [TestMethod]
    public void ARangeFollowsItsFrames_AndOneWhoseFramesAreGoneKeepsTheFrameInTheirPlace()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 6, frameRate: 1);
        var across = AddRange(animation, 1, 4);
        var inside = AddRange(animation, 2, 3);
        var before = AddRange(animation, 0, 1);

        int emptied = AnimationFrameLinks.MoveRanges(animation, KeyFrameEdits.Delete(animation, 2, 3));

        Assert.AreEqual(1, emptied);
        Assert.AreEqual((1, 2), (across.InFrame, across.OutFrame));
        Assert.AreEqual((2, 2), (inside.InFrame, inside.OutFrame));
        Assert.AreEqual((0, 1), (before.InFrame, before.OutFrame));
    }

    [TestMethod]
    [DataRow(1, 0, 1, true)]
    [DataRow(1, 0, 2, false)]
    [DataRow(1, 0, 9, true)]
    [DataRow(2, 1, 2, true)]
    [DataRow(2, 0, 4, false)]
    public void ARangeAtTheStartWhoseFramesAreGone_IsCountedToo(int frameRate, int first, int last, bool isEmptied)
    {
        // The first two key frames are deleted, or all when the range has the whole animation.
        bool isWhole = last == 9;
        var animation = KeyFrameEditsTests.Animation(keyFrames: isWhole ? 10 : 6, (byte)frameRate);
        var range = AddRange(animation, (ushort)first, (ushort)last);

        int emptied = AnimationFrameLinks.MoveRanges(animation, KeyFrameEdits.Delete(animation, 0, isWhole ? 9 : 1));

        Assert.AreEqual(isEmptied ? 1 : 0, emptied);
        Assert.AreEqual((0, 0), (range.InFrame, range.OutFrame));
    }

    [TestMethod]
    [DataRow(0, 0, 9, 1)]
    [DataRow(0, 0, 8, 0)]
    [DataRow(5, 5, 9, 1)]
    [DataRow(5, 6, 9, 0)]
    [DataRow(10, 0, 9, 0)]
    public void ARangeThatEndsAfterTheLastFrame_IsCountedWhenItsFramesAreGone(int rangeStart, int first, int last, int expected)
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 10, 1);
        AddRange(animation, (ushort)rangeStart, 10);

        Assert.AreEqual(expected, AnimationFrameLinks.MoveRanges(animation, KeyFrameEdits.Delete(animation, first, last)));
    }

    [TestMethod]
    public void AReversalTurnsOnlyTheRangesInsideItAround()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 6, frameRate: 1);
        var inside = AddRange(animation, 1, 2);
        var across = AddRange(animation, 2, 5);

        int emptied = AnimationFrameLinks.MoveRanges(animation, KeyFrameEdits.Reverse(animation, 0, 4));

        Assert.AreEqual(0, emptied);
        Assert.AreEqual((2, 3), (inside.InFrame, inside.OutFrame));
        Assert.AreEqual((2, 5), (across.InFrame, across.OutFrame));
    }

    [TestMethod]
    public void ARangeThatEndsAfterTheLastFrame_TurnsAroundWithTheWholeAnimation()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 5, frameRate: 1);
        var toTheEnd = AddRange(animation, 3, 5);

        _ = AnimationFrameLinks.MoveRanges(animation, KeyFrameEdits.Reverse(animation, 0, 4));

        Assert.AreEqual((0, 1), (toTheEnd.InFrame, toTheEnd.OutFrame));
    }

    [TestMethod]
    public void TheLinksOfOtherAnimationsFollow_ButTheFirstFrameStaysTheFirst()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 4, frameRate: 1);
        var other = new WadAnimation { NextAnimation = 3, NextFrame = 2 };
        var toStart = AddRange(other, 0, 1);
        var elsewhere = AddRange(other, 0, 1);
        (toStart.NextAnimation, toStart.NextLowFrame, toStart.NextHighFrame) = (3, 0, 2);
        (elsewhere.NextAnimation, elsewhere.NextLowFrame, elsewhere.NextHighFrame) = (1, 2, 2);

        var map = KeyFrameEdits.Insert(animation, 0, [KeyFrameEdits.CreateRestPose(2)]);

        Assert.IsTrue(AnimationFrameLinks.MoveLinks(other, 3, map));
        Assert.AreEqual(3, other.NextFrame);
        Assert.AreEqual((0, 3), (toStart.NextLowFrame, toStart.NextHighFrame));
        Assert.AreEqual((2, 2), (elsewhere.NextLowFrame, elsewhere.NextHighFrame));
        Assert.IsFalse(AnimationFrameLinks.MoveLinks(other, 3, KeyFrameEdits.Reverse(animation, 0, 4)), "A reversal moves no link.");
    }

    [TestMethod]
    public void ASplitGivesEachPartWhatBelongsToItsFrames()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 5, frameRate: 2);
        (animation.StartVelocity, animation.EndVelocity, animation.StateId) = (0.0f, 8.0f, 7);
        animation.AnimCommands.AddRange(
        [
            new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 4 },
            new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 5 },
            new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter1 = 1 }
        ]);
        _ = AddRange(animation, 1, 3);
        _ = AddRange(animation, 2, 8);
        _ = AddRange(animation, 5, 6);
        var original = animation.KeyFrames.ToList();
        var second = animation.Clone();
        second.KeyFrames.Clear();
        second.KeyFrames.AddRange(original);

        AnimationSplit.Divide(animation, 2, second);

        CollectionAssert.AreEqual(original.Take(3).ToList(), animation.KeyFrames);
        CollectionAssert.AreEqual(original.Skip(2).ToList(), second.KeyFrames);
        Assert.AreEqual((4, 4), (animation.EndFrame, second.EndFrame));
        Assert.AreEqual((0.0f, 4.0f), (animation.StartVelocity, animation.EndVelocity));
        Assert.AreEqual((4.0f, 8.0f), (second.StartVelocity, second.EndVelocity));
        Assert.AreEqual(4, animation.AnimCommands.Single().Parameter1);
        CollectionAssert.AreEqual(
            new[] { (WadAnimCommandType.FlipEffect, (short)1), (WadAnimCommandType.SetPosition, (short)1) },
            second.AnimCommands.Select(static command => (command.Type, command.Parameter1)).ToList());
        CollectionAssert.AreEqual(new[] { (1, 3), (2, 4) }, Ranges(animation));
        CollectionAssert.AreEqual(new[] { (0, 4), (1, 2) }, Ranges(second));
    }

    [TestMethod]
    public void ASplitWithAFrameRateOfZero_CountsAKeyFrameAsOneGameFrame()
    {
        var animation = KeyFrameEditsTests.Animation(keyFrames: 6, frameRate: 1);
        animation.FrameRate = 0;
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 2 });
        var second = animation.Clone();

        AnimationSplit.Divide(animation, 3, second);

        Assert.AreEqual((4, 3), (animation.KeyFrames.Count, animation.EndFrame));
        Assert.AreEqual((3, 2), (second.KeyFrames.Count, second.EndFrame));
        Assert.AreEqual((1, 0), (animation.AnimCommands.Count, second.AnimCommands.Count));
    }

    [TestMethod]
    public void TheLinksPastASplitLeadToTheSecondPart()
    {
        var other = new WadAnimation { NextAnimation = 1, NextFrame = 6 };
        var past = AddRange(other, 0, 1);
        var across = AddRange(other, 0, 1);
        (past.NextAnimation, past.NextLowFrame, past.NextHighFrame) = (1, 5, 7);
        (across.NextAnimation, across.NextLowFrame, across.NextHighFrame) = (1, 3, 7);

        Assert.IsTrue(AnimationSplit.MoveLinks(other, 1, 9, 4));

        Assert.AreEqual((9, 2), (other.NextAnimation, other.NextFrame));
        Assert.AreEqual((9, 1, 3), (past.NextAnimation, past.NextLowFrame, past.NextHighFrame));
        Assert.AreEqual((1, 3, 4), (across.NextAnimation, across.NextLowFrame, across.NextHighFrame));
        Assert.IsFalse(AnimationSplit.MoveLinks(other, 1, 9, 4));
    }

    private static WadAnimDispatch AddRange(WadAnimation animation, ushort first, ushort last)
    {
        var dispatch = new WadAnimDispatch(first, last, 0, 0);
        var change = new WadStateChange();
        change.Dispatches.Add(dispatch);
        animation.StateChanges.Add(change);

        return dispatch;
    }

    private static (int, int)[] Ranges(WadAnimation animation)
        => [.. animation.StateChanges.SelectMany(static change => change.Dispatches).Select(static dispatch => ((int)dispatch.InFrame, (int)dispatch.OutFrame))];
}
