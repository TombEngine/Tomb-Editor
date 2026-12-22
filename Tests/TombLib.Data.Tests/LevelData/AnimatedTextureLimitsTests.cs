using System;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;

namespace TombLib.Data.Tests.LevelData;

/// <summary>The limits of the animated texture sets that the commands of the editors share.</summary>
[TestClass]
public sealed class AnimatedTextureLimitsTests
{
    [TestMethod]
    [DataRow(0, false)]
    [DataRow(1, true)]
    [DataRow(AnimatedTextureLimits.MaxFrames, true)]
    [DataRow(AnimatedTextureLimits.MaxFrames + 1, false)]
    public void TheNumberOfFramesHasARange(int count, bool fits)
        => AssertFits(fits, () => AnimatedTextureLimits.RequireFrameCount(count));

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(1, true)]
    [DataRow(AnimatedTextureLimits.MaxRepeat, true)]
    [DataRow(AnimatedTextureLimits.MaxRepeat + 1, false)]
    public void TheRepeatHasARange(int repeat, bool fits)
        => AssertFits(fits, () => AnimatedTextureLimits.RequireRepeat(repeat));

    [TestMethod]
    [DataRow(0.0f, null, null, null)]
    [DataRow(121.0f, null, null, null)]
    [DataRow(float.NaN, null, null, null)]
    [DataRow(null, 65, null, null)]
    [DataRow(null, null, 361.0f, null)]
    [DataRow(null, null, null, -1.0f)]
    public void ASpeedOutOfItsRangeIsRefused(float? fps, int? uvRotate, float? direction, float? speed)
        => AssertFits(false, () => AnimatedTextureLimits.SetSpeeds(new AnimatedTextureSet(), fps, uvRotate, direction, speed));

    [TestMethod]
    public void OnlyTheGivenSpeedsAreWritten()
    {
        var set = new AnimatedTextureSet { Fps = 10.0f, UvRotate = 3, TenUvRotateDirection = 90.0f, TenUvRotateSpeed = 2.0f };

        AnimatedTextureLimits.SetSpeeds(set, null, -64, null, 0.0f);

        Assert.AreEqual((10.0f, -64, 90.0f, 0.0f), (set.Fps, set.UvRotate, set.TenUvRotateDirection, set.TenUvRotateSpeed));
    }

    [TestMethod]
    public void AKindThatTheEngineDoesNotPlayIsNamedWithThoseThatItPlays()
    {
        Assert.IsNull(AnimatedTextureLimits.DescribeUnsupported(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames));

        string reason = AnimatedTextureLimits.DescribeUnsupported(TRVersion.Game.TR4, AnimatedTextureAnimationType.Video);

        StringAssert.Contains(reason, "Video");
        StringAssert.Contains(reason, "Frames");
    }

    private static void AssertFits(bool fits, Action check)
    {
        if (fits)
            check();
        else
            _ = Assert.ThrowsException<ArgumentException>(check);
    }
}
