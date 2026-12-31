using System;
using System.Linq;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Analysis;

/// <summary>The repairs of the Animation Fixer: each fixes what breaks its rule, only when it is asked for, and reports the animations that changed.</summary>
[TestClass]
public sealed class WadAnimationFixerTests
{
    private static readonly WadAnimationFix[] s_links = [.. Enum.GetValues<WadAnimationFix>().Where(static fix => fix is not WadAnimationFix.Name)];

    [TestMethod]
    public void EveryBrokenLinkAndRangeIsRepaired()
    {
        var animations = Animations(out var dispatch);

        var changed = WadAnimationFixer.Fix(animations, [0, 1], s_links, TRVersion.Game.TR4, uint.MaxValue);

        CollectionAssert.AreEqual(new[] { 0, 1 }, changed.ToArray());
        Assert.AreEqual(4, animations[1].EndFrame);
        Assert.AreEqual((1, 4), (animations[0].NextAnimation, animations[0].NextFrame), "The next frame meets the end frame that was repaired after it in the list.");
        Assert.AreEqual((2, 2), (dispatch.InFrame, dispatch.OutFrame));
        Assert.AreEqual((1, 4), (dispatch.NextAnimation, dispatch.NextLowFrame));

        Assert.AreEqual(0, WadAnimationFixer.Fix(animations, [0, 1], s_links, TRVersion.Game.TR4, uint.MaxValue).Count, "Nothing is left to repair.");
    }

    [TestMethod]
    public void OnlyTheChosenRepairsOfTheChosenAnimationsRun()
    {
        var animations = Animations(out var dispatch);

        var changed = WadAnimationFixer.Fix(animations, [0], [WadAnimationFix.EndFrame, WadAnimationFix.StateChangeRanges], TRVersion.Game.TR4, uint.MaxValue);

        CollectionAssert.AreEqual(new[] { 0 }, changed.ToArray());
        Assert.AreEqual((2, 2), (dispatch.InFrame, dispatch.OutFrame));
        Assert.AreEqual(9, dispatch.NextAnimation);
        Assert.AreEqual(50, animations[1].EndFrame);
        Assert.AreEqual(0, WadAnimationFixer.Fix(animations, [0, 1], [], TRVersion.Game.TR4, uint.MaxValue).Count);
    }

    [TestMethod]
    public void AnAnimationWithoutKeyFramesEndsAtItsFirstFrame()
    {
        var animation = new WadAnimation { EndFrame = 3 };

        _ = WadAnimationFixer.Fix([animation], [0], [WadAnimationFix.EndFrame], TRVersion.Game.TR4, uint.MaxValue);

        Assert.AreEqual(0, animation.EndFrame);
        Assert.AreEqual(0, WadAnimationFixer.Fix([animation], [0], [WadAnimationFix.EndFrame], TRVersion.Game.TR4, uint.MaxValue).Count);
    }

    // The first animation has three frames and links that lead past the second one; the second has five frames and an end frame past them.
    private static WadAnimation[] Animations(out WadAnimDispatch dispatch)
    {
        var first = new WadAnimation { EndFrame = 2, NextAnimation = 3, NextFrame = 20 };
        var second = new WadAnimation { EndFrame = 50, NextAnimation = 0, NextFrame = 0 };

        for (int i = 0; i < 5; i++)
        {
            if (i < 3)
                first.KeyFrames.Add(new WadKeyFrame());

            second.KeyFrames.Add(new WadKeyFrame());
        }

        dispatch = new WadAnimDispatch(30, 20, 9, 30);

        var change = new WadStateChange();
        change.Dispatches.Add(dispatch);
        first.StateChanges.Add(change);

        return [first, second];
    }
}
