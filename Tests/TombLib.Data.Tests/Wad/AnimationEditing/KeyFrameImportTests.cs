#nullable enable

using System.Linq;
using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace TombLib.Data.Tests.Wad.AnimationEditing;

/// <summary>An animation that gets the key frames of a file keeps everything else, and nothing of it names a frame that it does not have.</summary>
[TestClass]
public sealed class KeyFrameImportTests
{
    [TestMethod]
    public void AsManyFramesChangeNothingButTheFrames()
    {
        var animation = Create(6, 2, 9);
        var report = KeyFrameImport.Import(animation, Source(6), false);

        Assert.AreEqual((2, 9), (animation.FrameRate, animation.EndFrame));
        CollectionAssert.AreEqual(new[] { "0-9", "4-10", "8-8" }, Ranges(animation));
        CollectionAssert.AreEqual(new[] { 2, 10 }, Commands(animation));
        Assert.AreEqual((0, 0, true), (report.MovedCommands, report.ShortenedRanges, report.KeepsOldBoxes));

        for (int i = 0; i < 6; i++)
        {
            Assert.AreEqual(100.0f + i, animation.KeyFrames[i].Offset.X);
            Assert.AreEqual((float)i, animation.KeyFrames[i].BoundingBox.Maximum.Y, "The box of the old frame stays.");
        }

        Assert.AreEqual(("Old", 7, 3, 1), (animation.Name, (int)animation.StateId, (int)animation.NextAnimation, (int)animation.NextFrame));
    }

    [TestMethod]
    public void FewerFramesTakeWhatIsPastTheEndToTheLastFrame()
    {
        var animation = Create(6, 2, 9);
        var report = KeyFrameImport.Import(animation, Source(3), false);

        // The last game frame is 4 now, and the animation ends one frame before it, as it did.
        Assert.AreEqual((2, 3), (animation.FrameRate, animation.EndFrame));
        CollectionAssert.AreEqual(new[] { "0-3", "4-4", "4-4" }, Ranges(animation));
        CollectionAssert.AreEqual(new[] { 2, 4 }, Commands(animation));
        Assert.AreEqual((1, 2), (report.MovedCommands, report.ShortenedRanges));

        // A link of another animation follows too.
        var other = new WadAnimation { NextAnimation = 5, NextFrame = 8 };
        Assert.IsTrue(AnimationFrameLinks.MoveLinks(other, 5, report.Map));
        Assert.AreEqual(4, other.NextFrame);
    }

    [TestMethod]
    public void MoreFramesKeepTheNumbers_AndAStateChangeOfTheWholeAnimationStaysOne()
    {
        var animation = Create(6, 1, 5);
        var report = KeyFrameImport.Import(animation, Source(9), false);

        Assert.AreEqual((1, 8), (animation.FrameRate, animation.EndFrame));
        CollectionAssert.AreEqual(new[] { "0-12", "4-13", "11-11" }, Ranges(animation), "The end that was past the last frame keeps its distance to it.");
        Assert.AreEqual((0, 0), (report.MovedCommands, report.ShortenedRanges));
        Assert.AreEqual(5.0f, animation.KeyFrames[8].BoundingBox.Maximum.Y, "A frame past the old end gets the last box.");
    }

    [TestMethod]
    public void AFileWithEveryGameFrameKeepsTheTiming()
    {
        var animation = Create(6, 2, 9);
        var report = KeyFrameImport.Import(animation, Source(11), false);

        Assert.AreEqual((1, 9, 11), (animation.FrameRate, animation.EndFrame, animation.KeyFrames.Count));
        CollectionAssert.AreEqual(new[] { "0-9", "4-10", "8-8" }, Ranges(animation));
        Assert.AreEqual((2, 1), (report.OldFrameRate, report.FrameRate));
        Assert.AreEqual(1.5f, animation.KeyFrames[3].BoundingBox.Maximum.Y, "A frame between two old ones has the box that the game blends.");
    }

    [TestMethod]
    public void AFileWithItsOwnTimingBringsItsRateItsEndAndItsBoxes()
    {
        var source = Source(4);
        source.FrameRate = 3;
        source.EndFrame = 8;
        source.KeyFrames[1] = KeyFrameEdits.Create(default, new BoundingBox(default, new Vector3(1, 50, 1)), source.KeyFrames[1].Angles);

        var animation = Create(6, 2, 9);
        var report = KeyFrameImport.Import(animation, source, true);

        Assert.AreEqual((3, 8), (animation.FrameRate, animation.EndFrame));
        Assert.AreEqual(50.0f, animation.KeyFrames[1].BoundingBox.Maximum.Y);
        Assert.IsFalse(report.KeepsOldBoxes);
        CollectionAssert.AreEqual(new[] { "0-8", "4-9", "8-8" }, Ranges(animation));
    }

    private static string[] Ranges(WadAnimation animation)
        => [.. animation.StateChanges.SelectMany(static change => change.Dispatches).Select(static dispatch => dispatch.InFrame + "-" + dispatch.OutFrame)];

    private static int[] Commands(WadAnimation animation)
        => [.. animation.AnimCommands.Where(static command => command.FrameBased).Select(static command => (int)command.Parameter1)];

    private static WadAnimation Source(int count)
    {
        var animation = new WadAnimation { Name = "New", FrameRate = 1, EndFrame = (ushort)(count - 1) };

        for (int i = 0; i < count; i++)
            animation.KeyFrames.Add(KeyFrameEdits.Create(new Vector3(100 + i, 0, 0), new BoundingBox(), [new WadKeyFrameRotation()]));

        return animation;
    }

    private static WadAnimation Create(int count, byte frameRate, ushort endFrame)
    {
        var animation = Source(count);

        animation.Name = "Old";
        animation.FrameRate = frameRate;
        animation.EndFrame = endFrame;
        animation.StateId = 7;
        animation.NextAnimation = 3;
        animation.NextFrame = 1;

        for (int i = 0; i < count; i++)
            animation.KeyFrames[i] = KeyFrameEdits.Create(default, new BoundingBox(default, new Vector3(0, i, 0)), animation.KeyFrames[i].Angles);

        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 2 });
        animation.AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 10 });

        var change = new WadStateChange { StateId = 2 };
        change.Dispatches.Add(new WadAnimDispatch(0, 9, 1, 0));
        change.Dispatches.Add(new WadAnimDispatch(4, 10, 1, 0));
        change.Dispatches.Add(new WadAnimDispatch(8, 8, 1, 0));
        animation.StateChanges.Add(change);

        return animation;
    }
}
