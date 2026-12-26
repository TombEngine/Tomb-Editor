using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Wad;
using TombLib.Wad.SkeletonEditing;

namespace TombLib.Data.Tests.Wad.SkeletonEditing;

/// <summary>The rotations of the key frames follow the bones when a skeleton changes, and the links give each bone its parent.</summary>
[TestClass]
public sealed class SkeletonEditsTests
{
    [TestMethod]
    public void AnAddedBoneHasNoRotation_AndTheOthersKeepTheirs()
    {
        var bones = new List<string> { "root", "spine", "head" };
        var animation = Animation(3, 3);

        SkeletonEdits.Insert(bones, 1, "new", [animation]);

        CollectionAssert.AreEqual(new[] { "root", "new", "spine", "head" }, bones);
        AssertYaws(animation, 0, 10, 0, 20, 30);
        AssertYaws(animation, 1, 10, 0, 20, 30);
    }

    [TestMethod]
    public void ABoneAtTheEndGetsARotationToo()
    {
        var bones = new List<string> { "root", "spine" };
        var animation = Animation(2);

        SkeletonEdits.Insert(bones, 2, "new", [animation]);

        AssertYaws(animation, 0, 10, 20, 0);
    }

    [TestMethod]
    public void ARemovedBoneTakesItsRotationWithIt()
    {
        var bones = new List<string> { "root", "spine", "head" };
        var animation = Animation(3);

        SkeletonEdits.Remove(bones, 1, [animation]);

        CollectionAssert.AreEqual(new[] { "root", "head" }, bones);
        AssertYaws(animation, 0, 10, 30);
    }

    [TestMethod]
    public void ARestoredBoneGetsItsRotationsBack_AndAKeyFrameThatHadNoneStaysAsItWas()
    {
        var bones = new List<string> { "root", "spine", "head" };
        var animation = Animation(3, 1);

        var rotations = SkeletonEdits.Remove(bones, 1, [animation]);
        SkeletonEdits.Restore(bones, 1, "spine", rotations, [animation]);

        CollectionAssert.AreEqual(new[] { "root", "spine", "head" }, bones);
        AssertYaws(animation, 0, 10, 20, 30);
        AssertYaws(animation, 1, 10);
    }

    [TestMethod]
    public void SwappedBonesKeepTheirRotations()
    {
        var bones = new List<string> { "root", "spine", "head" };
        var animation = Animation(3);

        SkeletonEdits.Swap(bones, 2, 1, [animation]);

        CollectionAssert.AreEqual(new[] { "root", "head", "spine" }, bones);
        AssertYaws(animation, 0, 10, 30, 20);
    }

    [TestMethod]
    public void AKeyFrameOfASmallerSkeletonStaysAsItIs()
    {
        var bones = new List<string> { "root", "spine", "head", "hand" };
        var animation = Animation(1);

        SkeletonEdits.Insert(bones, 3, "new", [animation]);
        SkeletonEdits.Swap(bones, 1, 0, [animation]);
        SkeletonEdits.Remove(bones, 2, [animation]);

        AssertYaws(animation, 0, 10);
    }

    [TestMethod]
    public void TheLinksGiveTheParents()
    {
        // Root, spine (push), left arm, right arm (read), head (pop): push remembers the bone before the one that pushes.
        AssertParents(
            [WadLinkOpcode.NotUseStack, WadLinkOpcode.Push, WadLinkOpcode.NotUseStack, WadLinkOpcode.Read, WadLinkOpcode.Pop],
            null, 0, 1, 0, 0);

        AssertParents(
            [WadLinkOpcode.NotUseStack, WadLinkOpcode.Push, WadLinkOpcode.Push, WadLinkOpcode.Pop, WadLinkOpcode.Pop],
            null, 0, 1, 1, 0);
    }

    [TestMethod]
    public void ABoneWithNothingRememberedHangsOnNothing()
        => AssertParents([WadLinkOpcode.NotUseStack, WadLinkOpcode.Pop, WadLinkOpcode.NotUseStack, WadLinkOpcode.Read], null, null, 1, null);

    private static void AssertParents(IReadOnlyList<WadLinkOpcode> links, params int?[] expected)
        => CollectionAssert.AreEqual(expected, SkeletonEdits.GetParents(links).ToArray());

    private static void AssertYaws(WadAnimation animation, int keyFrame, params float[] expected)
        => CollectionAssert.AreEqual(expected, animation.KeyFrames[keyFrame].Angles.ConvertAll(static angle => angle.Rotations.Y).ToArray());

    // Every bone is turned by ten degrees more than the one before it.
    private static WadAnimation Animation(params int[] bonesOfKeyFrames)
    {
        var animation = new WadAnimation();

        foreach (int bones in bonesOfKeyFrames)
        {
            var keyFrame = new WadKeyFrame();

            keyFrame.Angles.AddRange(Enumerable.Range(1, bones).Select(static bone => new WadKeyFrameRotation { Rotations = new Vector3(0.0f, bone * 10.0f, 0.0f) }));
            animation.KeyFrames.Add(keyFrame);
        }

        return animation;
    }
}
