using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Wad;
using WadTool.Features.Dialogs.AnimEditor;

namespace WadTool.Tests.Features.Dialogs.AnimationEditor;

/// <summary>
/// The keyframe edits of the animation editor: interpolated frames blend between their neighbours, a reversed range takes its anim commands along, a mirror swaps the paired
/// bones, and thinning removes every nth frame from the end.
/// </summary>
[TestClass]
public sealed class KeyFrameEditsTests
{
    [TestMethod]
    public void InterpolatedFramesReplaceTheFramesBetween_AndBlendTheRootTheBonesAndTheBoundingBox()
    {
        var first = Frame(Vector3.Zero, 0.0f, new BoundingBox(Vector3.Zero, Vector3.One));
        var between = Frame(new Vector3(500, 0, 0), 0.0f, new BoundingBox());
        var last = Frame(new Vector3(100, 0, 0), MathC.DegToRad(90.0f), new BoundingBox(Vector3.One, new Vector3(3)));
        List<KeyFrame> frames = [first, between, last];

        KeyFrameEdits.Interpolate(frames, Bones(2), 0, 2, 1);

        Assert.AreEqual(3, frames.Count);
        Assert.AreSame(first, frames[0]);
        Assert.AreSame(last, frames[2]);
        Assert.AreEqual(new Vector3(50, 0, 0), frames[1].Translations[0]);
        Assert.AreEqual(new BoundingBox(new Vector3(0.5f), new Vector3(2)), frames[1].BoundingBox);
        Assert.AreEqual(45.0f, MathC.RadToDeg(frames[1].Rotations[1]).Y, 0.01f, "The bones turn half way.");
    }

    [TestMethod]
    public void AReversedRangeTakesItsFrameBasedCommandsToTheMirroredFrames()
    {
        List<KeyFrame> frames = [.. Enumerable.Range(0, 4).Select(index => Frame(new Vector3(index, 0, 0), 0.0f, new BoundingBox()))];
        var original = frames.ToList();
        var animation = new WadAnimation { FrameRate = 2 };
        var sound = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter1 = 2 };
        var position = new WadAnimCommand { Type = WadAnimCommandType.SetPosition, Parameter1 = 2 };
        animation.AnimCommands.Add(sound);
        animation.AnimCommands.Add(position);

        KeyFrameEdits.Reverse(frames, animation, 0, 4);

        CollectionAssert.AreEqual(Enumerable.Reverse(original).ToList(), frames);
        Assert.AreEqual(6, sound.Parameter1);
        Assert.AreEqual(2, position.Parameter1, "A command that is not frame-based stays.");
    }

    [TestMethod]
    public void AMirrorSwapsTheTurnsOfPairedBones_TurnsALoneBoneTheOtherWay_AndFlipsTheWidth()
    {
        var frame = new KeyFrame { BoundingBox = new BoundingBox(new Vector3(-10, 0, 0), new Vector3(20, 5, 5)) };

        foreach (float degrees in new[] { 30.0f, 40.0f, 60.0f })
        {
            frame.Translations.Add(new Vector3(10, 2, 3));
            frame.TranslationsMatrices.Add(Matrix4x4.Identity);
            frame.Rotations.Add(new Vector3(0, MathC.DegToRad(degrees), 0));
            frame.Quaternions.Add(Quaternion.Identity);
        }

        KeyFrameEdits.Mirror([frame], [[0, -1], [1, 2]], 0, 0);

        Assert.AreEqual(new Vector3(-10, 2, 3), frame.Translations[0]);
        Assert.AreEqual(new BoundingBox(new Vector3(10, 0, 0), new Vector3(-20, 5, 5)), frame.BoundingBox);
        Assert.AreEqual(330.0f, MathC.RadToDeg(frame.Rotations[0]).Y, 0.01f);
        Assert.AreEqual(300.0f, MathC.RadToDeg(frame.Rotations[1]).Y, 0.01f);
        Assert.AreEqual(320.0f, MathC.RadToDeg(frame.Rotations[2]).Y, 0.01f);
    }

    [TestMethod]
    public void AMirrorFlipsTheDepthWhenMostFramesAreTurnedAQuarter()
    {
        var straight = Frame(Vector3.Zero, 0.0f, new BoundingBox());
        var turned = Frame(Vector3.Zero, 0.0f, new BoundingBox());
        turned.Rotations[0] = new Vector3(0, MathC.DegToRad(90.0f), 0);

        Assert.IsFalse(KeyFrameEdits.MirrorFlipsDepth([straight, turned]));
        Assert.IsTrue(KeyFrameEdits.MirrorFlipsDepth([straight, turned, turned]));
    }

    [TestMethod]
    public void ThinningRemovesTheLastFrameAndEveryNthFrameBeforeIt()
    {
        List<KeyFrame> frames = [.. Enumerable.Range(0, 5).Select(index => Frame(new Vector3(index, 0, 0), 0.0f, new BoundingBox()))];
        var kept = new[] { frames[1], frames[3] };

        KeyFrameEdits.DeleteEveryNth(frames, 2);

        CollectionAssert.AreEqual(kept, frames);
    }

    // A frame of two bones whose second bone turns by the given yaw.
    private static KeyFrame Frame(Vector3 root, float yaw, BoundingBox box)
    {
        var frame = new KeyFrame { BoundingBox = box };

        for (int bone = 0; bone < 2; bone++)
        {
            var rotation = new Vector3(0, bone == 1 ? yaw : 0.0f, 0);
            frame.Translations.Add(root);
            frame.TranslationsMatrices.Add(Matrix4x4.CreateTranslation(root));
            frame.Rotations.Add(rotation);
            frame.Quaternions.Add(Quaternion.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z));
        }

        return frame;
    }

    private static List<WadBone> Bones(int count)
        => [.. Enumerable.Range(0, count).Select(_ => new WadBone())];
}
