using System.Numerics;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;

namespace TombLib.Tests.Graphics;

/// <summary>The shared edits of the key frames of a wad animation, run on the key frames that the animation editor shows.</summary>
[TestClass]
public class AnimationNodeTests
{
    private const int BoneCount = 2;

    [TestMethod]
    public void AKeyFrameOfTheRendererKeepsItsValuesInTheWad()
    {
        var keyFrame = KeyFrameEdits.Create(
            new Vector3(1, 2, 3),
            new BoundingBox(new Vector3(-1, 5, -2), new Vector3(1, 0, 2)),
            [new WadKeyFrameRotation { Rotations = new Vector3(10, 200, 350) }, new WadKeyFrameRotation { Rotations = new Vector3(0, 90, 45) }]);

        var stored = KeyFrame.FromWad(keyFrame, BoneCount).ToWad();

        Assert.AreEqual(keyFrame.Offset, stored.Offset);
        Assert.AreEqual(keyFrame.BoundingBox, stored.BoundingBox);

        for (int bone = 0; bone < BoneCount; bone++)
            Assert.AreEqual(0.0f, Vector3.Distance(keyFrame.Angles[bone].Rotations, stored.Angles[bone].Rotations), 0.001f);
    }

    [TestMethod]
    public void AnEditStartsFromTheKeyFramesOfTheRenderer_AndKeepsTheOnesThatItLeaves()
    {
        var node = CreateNode(3);
        var shown = node.DirectXAnimation.KeyFrames;

        // The pose was edited in the view: the wad animation still has the old one.
        shown[1].Translations[0] = new Vector3(50, 0, 0);
        shown[1].TranslationsMatrices[0] = Matrix4x4.CreateTranslation(50, 0, 0);

        node.EditKeyFrames(animation => _ = KeyFrameEdits.Interpolate(animation, 1, 2, 1));

        var edited = node.DirectXAnimation.KeyFrames;

        Assert.AreEqual(4, edited.Count);
        Assert.AreEqual(4, node.WadAnimation.KeyFrames.Count);
        Assert.AreSame(shown[0], edited[0]);
        Assert.AreSame(shown[1], edited[1]);
        Assert.AreSame(shown[2], edited[3]);
        Assert.AreEqual(new Vector3(35, 0, 0), edited[2].Translations[0]);
        Assert.AreEqual(new Vector3(35, 0, 0), edited[2].TranslationsMatrices[0].Translation);
    }

    private static AnimationNode CreateNode(int keyFrames)
    {
        var animation = new WadAnimation { FrameRate = 1, EndFrame = (ushort)(keyFrames - 1) };
        var bones = Enumerable.Range(0, BoneCount).Select(static _ => new WadBone { Mesh = new WadMesh() }).ToList();

        for (int i = 0; i < keyFrames; i++)
            animation.KeyFrames.Add(KeyFrameEdits.Create(new Vector3(i * 10, 0, 0), default, new WadKeyFrameRotation[BoneCount]));

        return new AnimationNode(animation, Animation.FromWad2(bones, animation), 0);
    }
}
